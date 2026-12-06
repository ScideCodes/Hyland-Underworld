using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using HylandUnderworld.Installer.Models;

namespace HylandUnderworld.Installer.Services;

/// <summary>Fetches GitHub releases, dependency metadata, and official MelonLoader / .NET runtime packages.</summary>
public sealed class GitHubReleaseService
{
    public const string RepoOwner = "ScideCodes";
    public const string RepoName = "Hyland-Underworld";
    private const string ReleasesApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases?per_page=30";

    private const string EmbeddedPayloadResource = "HylandUnderworld.Installer.payload.zip";
    private const string EmbeddedVersionResource = "HylandUnderworld.Installer.bundled_version.txt";

    private static readonly Regex GameVersionRegex = new(
        @"(?i)Schedule\s*I\s*(?:v(?:ersion)?\s*)?([0-9]+\.[0-9]+(?:\.[0-9]+)?[a-z0-9]*)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex MelonVersionRegex = new(
        @"(?i)MelonLoader\s*[:\s`v]*([0-9]+\.[0-9]+\.[0-9]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DotNetVersionRegex = new(
        @"(?i)\.NET\s*(?:Runtime)?\s*[:\s`v]*([0-9]+\.[0-9]+\.[0-9]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex S1ApiVersionRegex = new(
        @"(?i)S1API\s*[:\s`v]*([0-9]+\.[0-9]+\.[0-9]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly HttpClient _http;

    public GitHubReleaseService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HylandUnderworld-Setup", "1.0"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    public static bool HasEmbeddedPayload =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo(EmbeddedPayloadResource) is not null;

    public static string GetMelonLoaderDownloadUrl(string melonLoaderVersion, string? customUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(customUrl))
        {
            return customUrl;
        }

        string ver = melonLoaderVersion.Trim().TrimStart('v');
        return $"https://github.com/LavaGang/MelonLoader/releases/download/v{ver}/MelonLoader.x64.zip";
    }

    public static string GetDotNetRuntimeDownloadUrl(string dotNetVersion, string? customUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(customUrl))
        {
            return customUrl;
        }

        string ver = dotNetVersion.Trim().TrimStart('v');
        return $"https://builds.dotnet.microsoft.com/dotnet/Runtime/{ver}/dotnet-runtime-{ver}-win-x64.zip";
    }

    public static string ReadBundledVersionLabel()
    {
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedVersionResource);
            if (stream is null)
            {
                return "bundled";
            }

            using var reader = new StreamReader(stream);
            string text = reader.ReadToEnd().Trim();
            return string.IsNullOrWhiteSpace(text) ? "bundled" : text;
        }
        catch
        {
            return "bundled";
        }
    }

    public static ReleaseOption? CreateBundledFallbackOption()
    {
        if (!HasEmbeddedPayload)
        {
            return null;
        }

        long payloadBytes = 0;
        try
        {
            using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedPayloadResource);
            if (s is not null)
            {
                payloadBytes = s.Length;
            }
        }
        catch
        {
            // Ignore stream length failures.
        }

        string ver = ReadBundledVersionLabel();
        string shortVer = ver.Split('-')[0];
        return new ReleaseOption
        {
            Id = "bundled",
            TagName = ver,
            DisplayTitle = $"v{shortVer} — Offline Bundle (Built-in)",
            TargetGameVersion = "Schedule I v0.4.7f12",
            MelonLoaderVersion = "0.7.3",
            DotNetRuntimeVersion = "6.0.36",
            S1ApiVersion = "3.2.4",
            SummaryNotes = "Included inside setup (no internet needed).",
            AssetSizeBytes = payloadBytes,
            IsBundledFallback = true
        };
    }

    public static Stream OpenEmbeddedPayloadStream()
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedPayloadResource)
            ?? throw new InvalidOperationException("Embedded offline payload is missing from this installer executable.");
    }

    /// <summary>Loads GitHub releases newest-first with per-version MelonLoader/.NET requirements plus offline fallback.</summary>
    public async Task<(IReadOnlyList<ReleaseOption> Options, string StatusMessage)> FetchVersionsAsync(CancellationToken ct = default)
    {
        var results = new List<ReleaseOption>();
        string statusMessage;

        try
        {
            using HttpResponseMessage response = await _http.GetAsync(ReleasesApiUrl, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                statusMessage = $"GitHub API returned {(int)response.StatusCode}. Using offline bundle.";
            }
            else
            {
                string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(json);
                bool latestAssigned = false;

                foreach (JsonElement release in doc.RootElement.EnumerateArray())
                {
                    if (TryGetBool(release, "draft"))
                    {
                        continue;
                    }

                    (string? assetName, string? downloadUrl, long assetSize) = PickArchiveAsset(release);
                    if (downloadUrl is null || assetName is null)
                    {
                        continue;
                    }

                    string tag = TryGetString(release, "tag_name") ?? "unknown";
                    string name = TryGetString(release, "name") ?? tag;
                    string body = TryGetString(release, "body") ?? string.Empty;
                    bool prerelease = TryGetBool(release, "prerelease");
                    DateTimeOffset? published = TryGetDate(release, "published_at");

                    PackageManifest? sidecar = null;
                    if (PickManifestAssetUrl(release) is { } manifestUrl)
                    {
                        sidecar = await TryFetchManifestAsync(manifestUrl, ct).ConfigureAwait(false);
                    }

                    bool isLatest = !latestAssigned && !prerelease;
                    if (isLatest)
                    {
                        latestAssigned = true;
                    }

                    string targetGame = !string.IsNullOrWhiteSpace(sidecar?.GameVersion)
                        ? $"Schedule I v{sidecar.GameVersion.TrimStart('v')}"
                        : ExtractGameVersion(name, body);
                    string mlVer = !string.IsNullOrWhiteSpace(sidecar?.MelonLoaderVersion)
                        ? sidecar.MelonLoaderVersion
                        : ExtractVersionMatch(MelonVersionRegex, body, "0.7.3");
                    string dnVer = !string.IsNullOrWhiteSpace(sidecar?.DotNetRuntimeVersion)
                        ? sidecar.DotNetRuntimeVersion
                        : ExtractVersionMatch(DotNetVersionRegex, body, "6.0.36");
                    string s1Ver = !string.IsNullOrWhiteSpace(sidecar?.S1ApiVersion)
                        ? sidecar.S1ApiVersion
                        : ExtractVersionMatch(S1ApiVersionRegex, body, "3.2.4");

                    string badge = isLatest ? " — Latest" : prerelease ? " — Beta" : "";
                    string sizeLabel = assetSize > 0 ? $" · {assetSize / (1024d * 1024d):0.0} MB" : "";

                    results.Add(new ReleaseOption
                    {
                        Id = $"gh:{tag}",
                        TagName = tag,
                        DisplayTitle = $"{tag}{badge} ({targetGame}{sizeLabel})",
                        TargetGameVersion = targetGame,
                        MelonLoaderVersion = mlVer,
                        DotNetRuntimeVersion = dnVer,
                        S1ApiVersion = s1Ver,
                        MelonLoaderUrl = sidecar?.MelonLoaderUrl,
                        DotNetRuntimeUrl = sidecar?.DotNetRuntimeUrl,
                        SummaryNotes = CondenseReleaseNotes(body),
                        DownloadUrl = downloadUrl,
                        AssetName = assetName,
                        AssetSizeBytes = assetSize,
                        PublishedAt = published,
                        IsLatest = isLatest,
                        IsPrerelease = prerelease,
                        IsBundledFallback = false
                    });
                }

                statusMessage = results.Count > 0
                    ? $"Loaded {results.Count} release(s) from {RepoOwner}/{RepoName}."
                    : $"No releases found on {RepoOwner}/{RepoName}. Using offline bundle.";
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            statusMessage = $"Offline or GitHub unreachable ({ex.Message}). Using offline bundle.";
        }

        if (CreateBundledFallbackOption() is { } fallback)
        {
            results.Add(fallback);
        }

        return (results, statusMessage);
    }

    public Task<string> DownloadReleaseAssetAsync(
        ReleaseOption option,
        IProgress<InstallProgressUpdate>? progress,
        CancellationToken ct = default)
    {
        if (option.IsBundledFallback || string.IsNullOrWhiteSpace(option.DownloadUrl))
        {
            throw new InvalidOperationException("Cannot download a bundled fallback option.");
        }

        string safeTag = SanitizeSegment(option.TagName);
        string fileName = string.IsNullOrWhiteSpace(option.AssetName) ? $"{safeTag}.zip" : Path.GetFileName(option.AssetName);
        return DownloadCachedZipAsync(
            option.DownloadUrl,
            safeTag,
            fileName,
            option.AssetSizeBytes,
            $"mod package {option.TagName}",
            progress,
            2,
            18,
            ct);
    }

    public Task<string> DownloadDependencyZipAsync(
        string url,
        string fileName,
        string displayLabel,
        IProgress<InstallProgressUpdate>? progress,
        int startPct,
        int endPct,
        CancellationToken ct = default)
    {
        return DownloadCachedZipAsync(
            url,
            "dependencies",
            fileName,
            expectedBytes: 0,
            displayLabel,
            progress,
            startPct,
            endPct,
            ct);
    }

    private async Task<string> DownloadCachedZipAsync(
        string url,
        string subFolder,
        string fileName,
        long expectedBytes,
        string label,
        IProgress<InstallProgressUpdate>? progress,
        int startPct,
        int endPct,
        CancellationToken ct)
    {
        string cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HylandUnderworld", "SetupCache", subFolder);
        Directory.CreateDirectory(cacheDir);
        string targetPath = Path.Combine(cacheDir, fileName);

        if (File.Exists(targetPath) && IsValidZipFile(targetPath, expectedBytes))
        {
            progress?.Report(new InstallProgressUpdate
            {
                Percent = endPct,
                StatusText = $"Using cached {label}",
                LogLine = $"Cached {label}: {targetPath}"
            });
            return targetPath;
        }

        string partPath = targetPath + ".part";
        progress?.Report(new InstallProgressUpdate
        {
            Percent = startPct,
            StatusText = $"Downloading {label}...",
            LogLine = $"Downloading {label}: {url}"
        });

        using var downloadClient = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        downloadClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HylandUnderworld-Setup", "1.0"));

        using HttpResponseMessage response = await downloadClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? expectedBytes;
        await using (Stream remote = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var local = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            byte[] buffer = new byte[81920];
            long received = 0;
            int lastReportedPct = -1;

            while (true)
            {
                int read = await remote.ReadAsync(buffer, ct).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                await local.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                received += read;

                int pct = totalBytes > 0
                    ? startPct + (int)Math.Clamp(received * (double)(endPct - startPct) / totalBytes, 0, endPct - startPct)
                    : (startPct + endPct) / 2;

                if (pct != lastReportedPct)
                {
                    lastReportedPct = pct;
                    string mbDone = (received / (1024d * 1024d)).ToString("0.1", System.Globalization.CultureInfo.InvariantCulture);
                    string mbTotal = totalBytes > 0
                        ? $" / {(totalBytes / (1024d * 1024d)).ToString("0.1", System.Globalization.CultureInfo.InvariantCulture)} MB"
                        : " MB";
                    progress?.Report(new InstallProgressUpdate
                    {
                        Percent = pct,
                        StatusText = $"Downloading {label}: {mbDone}{mbTotal}"
                    });
                }
            }
        }

        if (!IsValidZipFile(partPath, expectedBytes))
        {
            File.Delete(partPath);
            throw new InvalidOperationException($"Downloaded archive for {label} failed zip validation.");
        }

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }

        File.Move(partPath, targetPath);
        string sizeMb = (new FileInfo(targetPath).Length / (1024d * 1024d)).ToString("0.1", System.Globalization.CultureInfo.InvariantCulture);
        progress?.Report(new InstallProgressUpdate
        {
            Percent = endPct,
            StatusText = $"Downloaded {label}",
            LogLine = $"Downloaded {label} ({sizeMb} MB) -> {targetPath}"
        });
        return targetPath;
    }

    private async Task<PackageManifest?> TryFetchManifestAsync(string url, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage res = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                return null;
            }

            string raw = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<PackageManifest>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            return null;
        }
    }

    private static bool IsValidZipFile(string path, long expectedBytes)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Length == 0 || (expectedBytes > 0 && info.Length != expectedBytes))
            {
                return false;
            }

            using ZipArchive z = ZipFile.OpenRead(path);
            return z.Entries.Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private static (string? Name, string? Url, long Size) PickArchiveAsset(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return (null, null, 0);
        }

        string? modName = null, modUrl = null;
        long modSize = 0;
        string? payloadName = null, payloadUrl = null;
        long payloadSize = 0;
        string? fallbackName = null, fallbackUrl = null;
        long fallbackSize = 0;

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = TryGetString(asset, "name");
            string? url = TryGetString(asset, "browser_download_url");
            long size = TryGetLong(asset, "size");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url) || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.Contains("Mod", StringComparison.OrdinalIgnoreCase))
            {
                (modName, modUrl, modSize) = (name, url, size);
            }
            else if (name.Contains("Payload", StringComparison.OrdinalIgnoreCase))
            {
                (payloadName, payloadUrl, payloadSize) = (name, url, size);
            }
            else if (fallbackUrl is null)
            {
                (fallbackName, fallbackUrl, fallbackSize) = (name, url, size);
            }
        }

        if (modUrl is not null)
        {
            return (modName, modUrl, modSize);
        }

        if (payloadUrl is not null)
        {
            return (payloadName, payloadUrl, payloadSize);
        }

        return (fallbackName, fallbackUrl, fallbackSize);
    }

    private static string? PickManifestAssetUrl(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = TryGetString(asset, "name");
            string? url = TryGetString(asset, "browser_download_url");
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url)
                && name.EndsWith("Manifest.json", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }

        return null;
    }

    private static string ExtractGameVersion(string name, string body)
    {
        Match match = GameVersionRegex.Match(name + "\n" + body);
        return match.Success ? $"Schedule I v{match.Groups[1].Value}" : "Schedule I v0.4.7";
    }

    private static string ExtractVersionMatch(Regex regex, string body, string fallback)
    {
        Match match = regex.Match(body);
        return match.Success ? match.Groups[1].Value : fallback;
    }

    private static string CondenseReleaseNotes(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        var lines = body
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith('#'))
            .Take(2);
        string joined = string.Join(" · ", lines);
        return joined.Length > 180 ? joined[..177] + "..." : joined;
    }

    private static string SanitizeSegment(string input)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(input.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    private static string? TryGetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool TryGetBool(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out JsonElement v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) && v.GetBoolean();

    private static long TryGetLong(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out JsonElement v) && v.TryGetInt64(out long l) ? l : 0;

    private static DateTimeOffset? TryGetDate(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out JsonElement v) && v.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(v.GetString(), out DateTimeOffset dt)
            ? dt
            : null;
}
