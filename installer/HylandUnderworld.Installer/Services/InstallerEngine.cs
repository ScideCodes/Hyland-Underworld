using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HylandUnderworld.Installer.Models;

namespace HylandUnderworld.Installer.Services;

/// <summary>Executes ordered installation (matching MelonLoader + .NET -> S1API -> Hyland Underworld) and clean uninstall.</summary>
public sealed class InstallerEngine
{
    private const string ReceiptRelativePath = @"UserData\HylandUnderworld.install.json";

    private sealed record PlannedArchiveEntry(
        ZipArchiveEntry Entry,
        InstallPhase Phase,
        string TargetRelativePath);

    public static InstallPlan BuildPlan(string gameDir, ReleaseOption release)
    {
        string normalized = string.IsNullOrWhiteSpace(gameDir) ? "<Select Schedule I folder>" : gameDir.Trim();
        var stages = new List<StagePreviewItem>
        {
            new()
            {
                Phase = InstallPhase.CoreLoader,
                StepLabel = "STEP 1 · CORE",
                ComponentName = $"MelonLoader {release.MelonLoaderVersion} + .NET {release.DotNetRuntimeVersion} Runtime",
                DestinationSummary = "version.dll, MelonLoader\\, UserData\\Loader.cfg",
                DetailNote = "Downloads exact matching MelonLoader & .NET if not bundled."
            },
            new()
            {
                Phase = InstallPhase.S1ApiFramework,
                StepLabel = "STEP 2 · API",
                ComponentName = $"S1API Modding Framework ({release.S1ApiVersion})",
                DestinationSummary = "Plugins\\, Mods\\S1API.Il2Cpp.MelonLoader.dll",
                DetailNote = "Disables S1API.Mono.MelonLoader.dll if present."
            },
            new()
            {
                Phase = InstallPhase.ModPackage,
                StepLabel = "STEP 3 · MOD",
                ComponentName = $"Hyland Underworld Mod ({release.TagName})",
                DestinationSummary = "Mods\\HylandUnderworld.dll",
                DetailNote = $"Target: {release.TargetGameVersion}."
            }
        };

        return new InstallPlan
        {
            GameDir = normalized,
            Release = release,
            Stages = stages,
            SavesPathNote = GameLocator.DefaultSavesNote
        };
    }

    public static InstallReceipt? TryReadReceipt(string? gameDir)
    {
        if (string.IsNullOrWhiteSpace(gameDir))
        {
            return null;
        }

        string receiptPath = Path.Combine(gameDir, ReceiptRelativePath);
        if (!File.Exists(receiptPath))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<InstallReceipt>(File.ReadAllText(receiptPath));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Installs exact matching MelonLoader + .NET -> S1API -> HylandUnderworld.dll in sequence.</summary>
    public async Task<InstallResult> InstallAsync(
        string gameDir,
        ReleaseOption release,
        GitHubReleaseService releaseService,
        IProgress<InstallProgressUpdate>? progress,
        CancellationToken ct = default)
    {
        if (!GameLocator.IsValidGameDir(gameDir))
        {
            throw new InvalidOperationException($"\"{gameDir}\" does not contain Schedule I.exe.");
        }

        if (GameLocator.IsGameRunning())
        {
            throw new InvalidOperationException("Schedule I is currently running. Close the game before installing.");
        }

        string fullGameDir = Path.GetFullPath(gameDir.Trim());
        Stream archiveStream;
        if (release.IsBundledFallback)
        {
            progress?.Report(new InstallProgressUpdate
            {
                Percent = 5,
                StatusText = "Opening offline bundle...",
                LogLine = $"Source: Embedded offline payload ({release.TagName})"
            });
            archiveStream = GitHubReleaseService.OpenEmbeddedPayloadStream();
        }
        else
        {
            string zipPath = await releaseService.DownloadReleaseAssetAsync(release, progress, ct).ConfigureAwait(false);
            archiveStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        await using (archiveStream)
        using (var modArchive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: false))
        {
            PackageManifest? manifest = ReadJsonEntry<PackageManifest>(modArchive, "MANIFEST.json");
            string modVersion = !string.IsNullOrWhiteSpace(manifest?.ModVersion)
                ? manifest.ModVersion
                : ReadTextEntry(modArchive, "VERSION.txt") ?? release.TagName;
            string mlVersion = !string.IsNullOrWhiteSpace(manifest?.MelonLoaderVersion)
                ? manifest.MelonLoaderVersion
                : release.MelonLoaderVersion;
            string dnVersion = !string.IsNullOrWhiteSpace(manifest?.DotNetRuntimeVersion)
                ? manifest.DotNetRuntimeVersion
                : release.DotNetRuntimeVersion;
            string? configTemplate = ReadTextEntry(modArchive, "config/Loader.cfg");

            List<PlannedArchiveEntry> modArchiveEntries = ClassifyArchiveEntries(modArchive);
            List<PlannedArchiveEntry> bundledCore = modArchiveEntries.Where(e => e.Phase == InstallPhase.CoreLoader).ToList();
            List<PlannedArchiveEntry> frameworkEntries = modArchiveEntries.Where(e => e.Phase == InstallPhase.S1ApiFramework).ToList();
            List<PlannedArchiveEntry> modEntries = modArchiveEntries.Where(e => e.Phase == InstallPhase.ModPackage).ToList();

            bool archiveHasMelonLoader = bundledCore.Any(e => e.TargetRelativePath.Equals("version.dll", StringComparison.OrdinalIgnoreCase));
            bool archiveHasDotNet = bundledCore.Any(e =>
                e.TargetRelativePath.Contains(Path.Combine("host", "fxr", dnVersion), StringComparison.OrdinalIgnoreCase));

            var installedRelPaths = new List<string>(800);
            int coreCount = 0;

            // ---------------- Stage 1: Matching MelonLoader + Matching .NET Runtime ----------------
            ReportPhase(progress, InstallPhase.CoreLoader, 20,
                $"Step 1/3 · Installing MelonLoader {mlVersion} + .NET {dnVersion}...",
                $"Stage 1/3: MelonLoader {mlVersion} + .NET {dnVersion} -> {fullGameDir}");

            if (archiveHasMelonLoader && archiveHasDotNet)
            {
                await ExtractEntriesAsync(
                    bundledCore.Select(e => (e.Entry, e.TargetRelativePath)).ToList(),
                    fullGameDir,
                    installedRelPaths,
                    progress,
                    InstallPhase.CoreLoader,
                    startPct: 22,
                    endPct: 68,
                    statusLabel: $"Step 1/3 · Extracting MelonLoader {mlVersion} + .NET {dnVersion}...",
                    ct: ct).ConfigureAwait(false);
                coreCount = bundledCore.Count;
            }
            else
            {
                // Clean old loader runtime folders before swapping MelonLoader / .NET versions cleanly
                CleanRuntimeSubfoldersForFreshCore(fullGameDir);

                // 1A. Download & extract exact MelonLoader version
                string mlUrl = GitHubReleaseService.GetMelonLoaderDownloadUrl(mlVersion, manifest?.MelonLoaderUrl ?? release.MelonLoaderUrl);
                string mlZipPath = await releaseService.DownloadDependencyZipAsync(
                    mlUrl,
                    $"MelonLoader-{mlVersion}-x64.zip",
                    $"MelonLoader {mlVersion}",
                    progress,
                    startPct: 20,
                    endPct: 35,
                    ct: ct).ConfigureAwait(false);

                await using (var mlFs = new FileStream(mlZipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var mlZip = new ZipArchive(mlFs, ZipArchiveMode.Read, leaveOpen: false))
                {
                    var mlFiles = mlZip.Entries
                        .Where(e => !string.IsNullOrEmpty(e.Name))
                        .Select(e => (e, e.FullName.Replace('/', Path.DirectorySeparatorChar)))
                        .ToList();

                    await ExtractEntriesAsync(
                        mlFiles,
                        fullGameDir,
                        installedRelPaths,
                        progress,
                        InstallPhase.CoreLoader,
                        startPct: 35,
                        endPct: 48,
                        statusLabel: $"Step 1/3 · Extracting MelonLoader {mlVersion}...",
                        ct: ct).ConfigureAwait(false);
                    coreCount += mlFiles.Count;
                }

                // 1B. Download & extract exact .NET runtime version into MelonLoader\dotnet\
                string dnUrl = GitHubReleaseService.GetDotNetRuntimeDownloadUrl(dnVersion, manifest?.DotNetRuntimeUrl ?? release.DotNetRuntimeUrl);
                string dnZipPath = await releaseService.DownloadDependencyZipAsync(
                    dnUrl,
                    $"dotnet-runtime-{dnVersion}-win-x64.zip",
                    $".NET {dnVersion} Runtime",
                    progress,
                    startPct: 48,
                    endPct: 62,
                    ct: ct).ConfigureAwait(false);

                string dotNetRoot = Path.Combine(fullGameDir, "MelonLoader", "dotnet");
                if (Directory.Exists(dotNetRoot))
                {
                    Directory.Delete(dotNetRoot, recursive: true);
                }

                await using (var dnFs = new FileStream(dnZipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dnZip = new ZipArchive(dnFs, ZipArchiveMode.Read, leaveOpen: false))
                {
                    var dnFiles = dnZip.Entries
                        .Where(e => !string.IsNullOrEmpty(e.Name))
                        .Select(e => (e, Path.Combine("MelonLoader", "dotnet", e.FullName.Replace('/', Path.DirectorySeparatorChar))))
                        .ToList();

                    await ExtractEntriesAsync(
                        dnFiles,
                        fullGameDir,
                        installedRelPaths,
                        progress,
                        InstallPhase.CoreLoader,
                        startPct: 62,
                        endPct: 70,
                        statusLabel: $"Step 1/3 · Extracting .NET {dnVersion} runtime...",
                        ct: ct).ConfigureAwait(false);
                    coreCount += dnFiles.Count;
                }
            }

            string hostFxrOverride = ConfigureLoaderCfg(fullGameDir, dnVersion, configTemplate, installedRelPaths, progress);

            // ---------------- Stage 2: S1API Framework ----------------
            ReportPhase(progress, InstallPhase.S1ApiFramework, 73,
                $"Step 2/3 · Installing S1API ({frameworkEntries.Count} files)...",
                $"Stage 2/3: S1API -> {Path.Combine(fullGameDir, "Plugins")} & {Path.Combine(fullGameDir, "Mods")}");

            await ExtractEntriesAsync(
                frameworkEntries.Select(e => (e.Entry, e.TargetRelativePath)).ToList(),
                fullGameDir,
                installedRelPaths,
                progress,
                InstallPhase.S1ApiFramework,
                startPct: 73,
                endPct: 86,
                statusLabel: "Step 2/3 · Installing S1API Framework...",
                ct: ct).ConfigureAwait(false);
            DisableMonoS1Api(fullGameDir, progress);

            // ---------------- Stage 3: Hyland Underworld Mod ----------------
            ReportPhase(progress, InstallPhase.ModPackage, 88,
                $"Step 3/3 · Installing Hyland Underworld {modVersion}...",
                $"Stage 3/3: Hyland Underworld -> {Path.Combine(fullGameDir, "Mods", "HylandUnderworld.dll")}");

            await ExtractEntriesAsync(
                modEntries.Select(e => (e.Entry, e.TargetRelativePath)).ToList(),
                fullGameDir,
                installedRelPaths,
                progress,
                InstallPhase.ModPackage,
                startPct: 88,
                endPct: 98,
                statusLabel: "Step 3/3 · Installing Hyland Underworld...",
                ct: ct).ConfigureAwait(false);

            string modDllPath = Path.Combine(fullGameDir, "Mods", "HylandUnderworld.dll");
            if (!File.Exists(modDllPath))
            {
                throw new InvalidOperationException($"Expected mod file was not created: {modDllPath}");
            }

            string modSha = ComputeSha256(modDllPath);
            if (!string.IsNullOrWhiteSpace(manifest?.ModSha256)
                && !string.Equals(manifest.ModSha256, modSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"SHA-256 mismatch on HylandUnderworld.dll (expected {manifest.ModSha256}, got {modSha}).");
            }

            WriteReceipt(fullGameDir, modVersion, release, modSha, installedRelPaths);
            progress?.Report(new InstallProgressUpdate
            {
                ActivePhase = InstallPhase.ModPackage,
                Percent = 100,
                StatusText = "Done! Launch Schedule I from Steam.",
                LogLine = $"Verified Mods\\HylandUnderworld.dll SHA-256: {modSha}\n" +
                          $"MelonLoader {mlVersion} + .NET {dnVersion} configured.\n" +
                          $"Saves untouched: {GameLocator.DefaultSavesNote}"
            });

            return new InstallResult
            {
                ModVersion = modVersion,
                GameDir = fullGameDir,
                CoreFilesCount = coreCount,
                FrameworkFilesCount = frameworkEntries.Count,
                ModFilesCount = modEntries.Count,
                ModSha256 = modSha,
                HostFxrOverride = hostFxrOverride
            };
        }
    }

    public Task<int> UninstallAsync(
        string gameDir,
        IProgress<InstallProgressUpdate>? progress,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            if (!GameLocator.IsValidGameDir(gameDir))
            {
                throw new InvalidOperationException($"\"{gameDir}\" does not contain Schedule I.exe.");
            }

            if (GameLocator.IsGameRunning())
            {
                throw new InvalidOperationException("Schedule I is currently running. Close the game before uninstalling.");
            }

            string fullGameDir = Path.GetFullPath(gameDir.Trim());
            var targets = new[]
            {
                "version.dll",
                "MelonLoader",
                @"Plugins\S1APILoader.MelonLoader.dll",
                @"Mods\HylandUnderworld.dll",
                @"Mods\S1API.Il2Cpp.MelonLoader.dll",
                @"Mods\S1API.Mono.MelonLoader.dll",
                @"Mods\S1API.Mono.MelonLoader.dll.disabled",
                @"Mods\S1API.Il2Cpp.MelonLoader.dll.disabled",
                @"UserData\Loader.cfg",
                ReceiptRelativePath,
                @"UserData\HylandUnderworld\music"
            };

            int removed = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                string fullTarget = Path.Combine(fullGameDir, targets[i]);
                int pct = (int)((i + 1) * 100d / targets.Length);

                if (Directory.Exists(fullTarget))
                {
                    Directory.Delete(fullTarget, recursive: true);
                    removed++;
                    progress?.Report(new InstallProgressUpdate
                    {
                        Percent = pct,
                        StatusText = $"Removing {targets[i]}...",
                        LogLine = $"Removed directory: {fullTarget}"
                    });
                }
                else if (File.Exists(fullTarget))
                {
                    File.Delete(fullTarget);
                    removed++;
                    progress?.Report(new InstallProgressUpdate
                    {
                        Percent = pct,
                        StatusText = $"Removing {targets[i]}...",
                        LogLine = $"Removed file: {fullTarget}"
                    });
                }
            }

            progress?.Report(new InstallProgressUpdate
            {
                Percent = 100,
                StatusText = removed > 0 ? $"Uninstalled ({removed} items removed)." : "Nothing to remove.",
                LogLine = $"Uninstall complete. Your saves were untouched: {GameLocator.DefaultSavesNote}"
            });
            return removed;
        }, ct);
    }

    private static void CleanRuntimeSubfoldersForFreshCore(string fullGameDir)
    {
        foreach (string sub in new[] { "Dependencies", "Documentation", "net35", "net472", "net6", "dotnet" })
        {
            string dir = Path.Combine(fullGameDir, "MelonLoader", sub);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    private static List<PlannedArchiveEntry> ClassifyArchiveEntries(ZipArchive archive)
    {
        var list = new List<PlannedArchiveEntry>();
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            string norm = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (norm.StartsWith("config/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "VERSION.txt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "MANIFEST.json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "README.txt", StringComparison.OrdinalIgnoreCase)
                || norm.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)
                || norm.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (norm.StartsWith("payload/", StringComparison.OrdinalIgnoreCase))
            {
                norm = norm["payload/".Length..];
            }

            if (string.IsNullOrWhiteSpace(norm))
            {
                continue;
            }

            InstallPhase phase = DeterminePhase(norm);
            string winRel = norm.Replace('/', Path.DirectorySeparatorChar);
            list.Add(new PlannedArchiveEntry(entry, phase, winRel));
        }

        return list;
    }

    private static InstallPhase DeterminePhase(string posixRel)
    {
        if (posixRel.StartsWith("Mods/HylandUnderworld", StringComparison.OrdinalIgnoreCase))
        {
            return InstallPhase.ModPackage;
        }

        if (posixRel.StartsWith("Plugins/", StringComparison.OrdinalIgnoreCase)
            || posixRel.StartsWith("Mods/S1API", StringComparison.OrdinalIgnoreCase))
        {
            return InstallPhase.S1ApiFramework;
        }

        if (posixRel.Equals("version.dll", StringComparison.OrdinalIgnoreCase)
            || posixRel.StartsWith("MelonLoader/", StringComparison.OrdinalIgnoreCase))
        {
            return InstallPhase.CoreLoader;
        }

        return InstallPhase.ModPackage;
    }

    private static async Task ExtractEntriesAsync(
        List<(ZipArchiveEntry Entry, string RelativePath)> items,
        string fullGameDir,
        List<string> installedRelPaths,
        IProgress<InstallProgressUpdate>? progress,
        InstallPhase phase,
        int startPct,
        int endPct,
        string statusLabel,
        CancellationToken ct)
    {
        int count = items.Count;
        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            (ZipArchiveEntry entry, string relPath) = items[i];
            string destination = Path.GetFullPath(Path.Combine(fullGameDir, relPath));
            if (!destination.StartsWith(fullGameDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unsafe archive path blocked: {relPath}");
            }

            string? parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            await using (Stream src = entry.Open())
            await using (var dst = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                await src.CopyToAsync(dst, ct).ConfigureAwait(false);
            }

            installedRelPaths.Add(relPath);

            if (phase != InstallPhase.CoreLoader || i == 0 || i == count - 1 || i % 30 == 0)
            {
                int pct = count == 0 ? endPct : startPct + (int)((i + 1) * (double)(endPct - startPct) / count);
                string? logLine = phase == InstallPhase.CoreLoader
                    ? (i == 0 ? $"  Writing -> {destination}" : null)
                    : $"  Writing -> {destination}";

                progress?.Report(new InstallProgressUpdate
                {
                    ActivePhase = phase,
                    Percent = pct,
                    StatusText = statusLabel,
                    LogLine = logLine
                });
            }
        }
    }

    private static string ConfigureLoaderCfg(
        string fullGameDir,
        string requestedDotNetVer,
        string? configTemplate,
        List<string> installedRelPaths,
        IProgress<InstallProgressUpdate>? progress)
    {
        string fxrRoot = Path.Combine(fullGameDir, "MelonLoader", "dotnet", "host", "fxr");
        if (!Directory.Exists(fxrRoot))
        {
            return string.Empty;
        }

        string preferred = Path.Combine(fxrRoot, requestedDotNetVer);
        string? versionDir = Directory.Exists(preferred)
            ? preferred
            : Directory.GetDirectories(fxrRoot).OrderByDescending(d => d).FirstOrDefault();

        if (versionDir is null)
        {
            return string.Empty;
        }

        string overridePath = Path.Combine(versionDir, "hostfxr.dll").Replace('\\', '/');
        string userData = Path.Combine(fullGameDir, "UserData");
        Directory.CreateDirectory(userData);
        string cfgPath = Path.Combine(userData, "Loader.cfg");

        if (!File.Exists(cfgPath))
        {
            string seed = string.IsNullOrWhiteSpace(configTemplate) ? "[loader]\r\n" : configTemplate;
            File.WriteAllText(cfgPath, seed, Encoding.ASCII);
        }

        string content = File.ReadAllText(cfgPath, Encoding.ASCII);
        string line = $"hostfxr_path_override = \"{overridePath}\"";
        if (Regex.IsMatch(content, @"(?m)^hostfxr_path_override\s*="))
        {
            content = Regex.Replace(content, @"(?m)^hostfxr_path_override\s*=.*$", line.Replace("$", "$$"));
        }
        else if (Regex.IsMatch(content, @"(?m)^\[loader\]\s*$"))
        {
            content = Regex.Replace(content, @"(?m)^\[loader\]\s*$", ("[loader]\r\n" + line).Replace("$", "$$"));
        }
        else
        {
            content = "[loader]\r\n" + line + "\r\n\r\n" + content;
        }

        File.WriteAllText(cfgPath, content, Encoding.ASCII);
        installedRelPaths.Add(@"UserData\Loader.cfg");

        progress?.Report(new InstallProgressUpdate
        {
            ActivePhase = InstallPhase.CoreLoader,
            Percent = 72,
            StatusText = "Step 1/3 · Configured .NET runtime path",
            LogLine = $"  Configured -> {cfgPath} (hostfxr_path_override = \"{overridePath}\")"
        });
        return overridePath;
    }

    private static void DisableMonoS1Api(string fullGameDir, IProgress<InstallProgressUpdate>? progress)
    {
        string mono = Path.Combine(fullGameDir, "Mods", "S1API.Mono.MelonLoader.dll");
        if (!File.Exists(mono))
        {
            return;
        }

        string disabled = mono + ".disabled";
        File.Move(mono, disabled, overwrite: true);
        progress?.Report(new InstallProgressUpdate
        {
            ActivePhase = InstallPhase.S1ApiFramework,
            Percent = 87,
            StatusText = "Step 2/3 · Disabled conflicting S1API Mono DLL",
            LogLine = $"  Renamed -> {mono} to S1API.Mono.MelonLoader.dll.disabled"
        });
    }

    private static void WriteReceipt(
        string fullGameDir,
        string modVersion,
        ReleaseOption release,
        string modSha,
        List<string> installedRelPaths)
    {
        string receiptPath = Path.Combine(fullGameDir, ReceiptRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);

        var receipt = new InstallReceipt
        {
            ModVersion = modVersion,
            ReleaseTag = release.TagName,
            TargetGameVersion = release.TargetGameVersion,
            Source = release.IsBundledFallback ? "BundledOffline" : (release.DownloadUrl ?? "GitHubRelease"),
            ModDllSha256 = modSha,
            InstalledAtUtc = DateTimeOffset.UtcNow,
            InstalledRelativePaths = installedRelPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };

        string json = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(receiptPath, json, Encoding.UTF8);
    }

    private static void ReportPhase(
        IProgress<InstallProgressUpdate>? progress,
        InstallPhase phase,
        int percent,
        string status,
        string log)
    {
        progress?.Report(new InstallProgressUpdate
        {
            ActivePhase = phase,
            Percent = percent,
            StatusText = status,
            LogLine = log
        });
    }

    private static string? ReadTextEntry(ZipArchive archive, string entryPath)
    {
        ZipArchiveEntry? entry = FindArchiveEntry(archive, entryPath);
        if (entry is null)
        {
            return null;
        }

        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd().Trim();
    }

    private static T? ReadJsonEntry<T>(ZipArchive archive, string entryPath)
    {
        string? raw = ReadTextEntry(archive, entryPath);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            return default;
        }
    }

    private static ZipArchiveEntry? FindArchiveEntry(ZipArchive archive, string posixName)
    {
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string norm = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.Equals(norm, posixName, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static string ComputeSha256(string path)
    {
        using FileStream fs = File.OpenRead(path);
        byte[] hash = SHA256.HashData(fs);
        return Convert.ToHexString(hash);
    }
}
