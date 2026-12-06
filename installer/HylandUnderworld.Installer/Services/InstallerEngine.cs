using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HylandUnderworld.Installer.Models;

namespace HylandUnderworld.Installer.Services;

/// <summary>Builds install plans, extracts dependencies before mod files in explicit phases, and cleanly uninstalls.</summary>
public sealed class InstallerEngine
{
    private const string ReceiptRelativePath = @"UserData\HylandUnderworld.install.json";

    private sealed record PlannedArchiveEntry(
        ZipArchiveEntry Entry,
        InstallPhase Phase,
        string TargetRelativePath);

    /// <summary>Builds a human-readable step-by-step plan showing exact components and destinations.</summary>
    public static InstallPlan BuildPlan(string gameDir, ReleaseOption release)
    {
        string normalized = string.IsNullOrWhiteSpace(gameDir) ? "<Select Schedule I folder>" : gameDir.Trim();
        var stages = new List<StagePreviewItem>
        {
            new()
            {
                Phase = InstallPhase.CoreLoader,
                StepLabel = "STEP 1 · REQUIRED CORE",
                ComponentName = "MelonLoader 0.7.3 + Bundled .NET 6.0.36 Runtime",
                DestinationSummary =
                    $"{Path.Combine(normalized, "version.dll")}\n" +
                    $"{Path.Combine(normalized, "MelonLoader")} (+ hostfxr .NET 6.0.36)\n" +
                    $"{Path.Combine(normalized, "UserData", "Loader.cfg")} (hostfxr_path_override)",
                DetailNote = "Bootstraps IL2CPP modding and configures Loader.cfg for the private runtime."
            },
            new()
            {
                Phase = InstallPhase.S1ApiFramework,
                StepLabel = "STEP 2 · REQUIRED API",
                ComponentName = "S1API Framework (Il2Cpp)",
                DestinationSummary =
                    $"{Path.Combine(normalized, "Plugins", "S1APILoader.MelonLoader.dll")}\n" +
                    $"{Path.Combine(normalized, "Mods", "S1API.Il2Cpp.MelonLoader.dll")}",
                DetailNote = "Also renames any active S1API.Mono.MelonLoader.dll to .disabled to avoid conflicts."
            },
            new()
            {
                Phase = InstallPhase.ModPackage,
                StepLabel = "STEP 3 · MOD",
                ComponentName = $"Hyland Underworld ({release.TagName})",
                DestinationSummary =
                    $"{Path.Combine(normalized, "Mods", "HylandUnderworld.dll")}\n" +
                    $"{Path.Combine(normalized, ReceiptRelativePath)}",
                DetailNote = $"Target compatibility: {release.TargetGameVersion}."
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

    /// <summary>Installs Stage 1 (Core Loader + .NET) -> Stage 2 (S1API) -> Stage 3 (HylandUnderworld.dll).</summary>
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
                Percent = 10,
                StatusText = "Opening bundled offline package...",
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
        using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: false))
        {
            PackageManifest? manifest = ReadJsonEntry<PackageManifest>(archive, "MANIFEST.json");
            string modVersion = manifest?.ModVersion is { Length: > 0 } mv
                ? mv
                : ReadTextEntry(archive, "VERSION.txt") ?? release.TagName;
            string? configTemplate = ReadTextEntry(archive, "config/Loader.cfg");

            List<PlannedArchiveEntry> entries = ClassifyArchiveEntries(archive);
            if (entries.Count == 0)
            {
                throw new InvalidOperationException("Archive contains no installable payload files.");
            }

            var installedRelPaths = new List<string>(entries.Count + 2);
            int total = entries.Count;
            int done = 0;

            var coreEntries = entries.Where(e => e.Phase == InstallPhase.CoreLoader).ToList();
            var frameworkEntries = entries.Where(e => e.Phase == InstallPhase.S1ApiFramework).ToList();
            var modEntries = entries.Where(e => e.Phase == InstallPhase.ModPackage).ToList();

            // Stage 1: MelonLoader + bundled .NET 6.0.36 runtime + Loader.cfg
            ReportPhaseHeader(progress, InstallPhase.CoreLoader, 22,
                $"Stage 1/3 — Installing MelonLoader + .NET 6.0.36 ({coreEntries.Count} files)",
                $"Installing MelonLoader + .NET runtime -> {Path.Combine(fullGameDir, "MelonLoader")} & version.dll");

            done = await ExtractPhaseEntriesAsync(coreEntries, fullGameDir, installedRelPaths, progress, 22, 68, done, total, ct).ConfigureAwait(false);
            string hostFxrOverride = ConfigureLoaderCfg(fullGameDir, configTemplate, installedRelPaths, progress);

            // Stage 2: S1API Framework
            ReportPhaseHeader(progress, InstallPhase.S1ApiFramework, 70,
                $"Stage 2/3 — Installing S1API Framework ({frameworkEntries.Count} files)",
                $"Installing S1API (Il2Cpp) -> {Path.Combine(fullGameDir, "Plugins")} & {Path.Combine(fullGameDir, "Mods")}");

            done = await ExtractPhaseEntriesAsync(frameworkEntries, fullGameDir, installedRelPaths, progress, 70, 86, done, total, ct).ConfigureAwait(false);
            DisableMonoS1Api(fullGameDir, progress);

            // Stage 3: Hyland Underworld Mod + Receipt
            ReportPhaseHeader(progress, InstallPhase.ModPackage, 88,
                $"Stage 3/3 — Installing Hyland Underworld {modVersion} ({modEntries.Count} files)",
                $"Installing mod -> {Path.Combine(fullGameDir, "Mods", "HylandUnderworld.dll")}");

            await ExtractPhaseEntriesAsync(modEntries, fullGameDir, installedRelPaths, progress, 88, 97, done, total, ct).ConfigureAwait(false);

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
                    $"SHA-256 verification failed for HylandUnderworld.dll (expected {manifest.ModSha256}, got {modSha}).");
            }

            WriteReceipt(fullGameDir, modVersion, release, modSha, installedRelPaths);
            progress?.Report(new InstallProgressUpdate
            {
                ActivePhase = InstallPhase.ModPackage,
                Percent = 100,
                StatusText = $"Installed Hyland Underworld {modVersion}",
                LogLine = $"Verified Mods\\HylandUnderworld.dll SHA-256: {modSha}\n" +
                          $"Wrote install receipt: {Path.Combine(fullGameDir, ReceiptRelativePath)}\n" +
                          $"Saves untouched: {GameLocator.DefaultSavesNote}"
            });

            return new InstallResult
            {
                ModVersion = modVersion,
                GameDir = fullGameDir,
                CoreFilesCount = coreEntries.Count,
                FrameworkFilesCount = frameworkEntries.Count,
                ModFilesCount = modEntries.Count,
                ModSha256 = modSha,
                HostFxrOverride = hostFxrOverride
            };
        }
    }

    /// <summary>Removes installed loader, S1API, and mod files cleanly without touching game saves.</summary>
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
                        StatusText = $"Removed {targets[i]}",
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
                        StatusText = $"Removed {targets[i]}",
                        LogLine = $"Removed file: {fullTarget}"
                    });
                }
            }

            progress?.Report(new InstallProgressUpdate
            {
                Percent = 100,
                StatusText = removed > 0 ? $"Uninstalled ({removed} items removed)" : "Nothing to uninstall",
                LogLine = $"Uninstall complete. Your saves were untouched: {GameLocator.DefaultSavesNote}"
            });
            return removed;
        }, ct);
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

    private static async Task<int> ExtractPhaseEntriesAsync(
        List<PlannedArchiveEntry> phaseEntries,
        string fullGameDir,
        List<string> installedRelPaths,
        IProgress<InstallProgressUpdate>? progress,
        int startPct,
        int endPct,
        int doneSoFar,
        int totalFiles,
        CancellationToken ct)
    {
        int count = phaseEntries.Count;
        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            PlannedArchiveEntry item = phaseEntries[i];
            string destination = Path.GetFullPath(Path.Combine(fullGameDir, item.TargetRelativePath));
            if (!destination.StartsWith(fullGameDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unsafe archive path blocked: {item.TargetRelativePath}");
            }

            string? parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            await using (Stream src = item.Entry.Open())
            await using (var dst = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                await src.CopyToAsync(dst, ct).ConfigureAwait(false);
            }

            installedRelPaths.Add(item.TargetRelativePath);
            doneSoFar++;

            if (item.Phase != InstallPhase.CoreLoader || i == 0 || i == count - 1 || i % 25 == 0)
            {
                int pct = count == 0 ? endPct : startPct + (int)((i + 1) * (double)(endPct - startPct) / count);
                string? logLine = item.Phase == InstallPhase.CoreLoader
                    ? (i == 0 ? $"  Writing -> {destination}" : null)
                    : $"  Writing -> {destination}";

                string statusLabel = item.Phase switch
                {
                    InstallPhase.CoreLoader => $"Step 1/3 · Installing MelonLoader + .NET ({doneSoFar}/{totalFiles})",
                    InstallPhase.S1ApiFramework => $"Step 2/3 · Installing S1API ({i + 1}/{count})",
                    _ => "Step 3/3 · Installing Hyland Underworld..."
                };

                progress?.Report(new InstallProgressUpdate
                {
                    ActivePhase = item.Phase,
                    Percent = pct,
                    StatusText = statusLabel,
                    LogLine = logLine
                });
            }
        }

        return doneSoFar;
    }

    private static string ConfigureLoaderCfg(
        string fullGameDir,
        string? configTemplate,
        List<string> installedRelPaths,
        IProgress<InstallProgressUpdate>? progress)
    {
        string fxrRoot = Path.Combine(fullGameDir, "MelonLoader", "dotnet", "host", "fxr");
        if (!Directory.Exists(fxrRoot))
        {
            return string.Empty;
        }

        string? versionDir = Directory.GetDirectories(fxrRoot).OrderByDescending(d => d).FirstOrDefault();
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
            Percent = 69,
            StatusText = "Configured Loader.cfg private .NET override",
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
            StatusText = "Disabled conflicting Mono S1API build",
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

    private static void ReportPhaseHeader(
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
