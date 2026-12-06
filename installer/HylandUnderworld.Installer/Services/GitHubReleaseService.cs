using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using HylandUnderworld.Installer.Models;

namespace HylandUnderworld.Installer.Services;

/// <summary>Fetches GitHub Releases for ScideCodes/Hyland-Underworld and resolves embedded offline fallback payloads.</summary>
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

    private readonly HttpClient _http;

    public GitHubReleaseService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HylandUnderworld-Setup", "1.0"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    public static bool HasEmbeddedPayload =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo(EmbeddedPayloadResource) is not null;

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
            // Size stays unknown if stream length unavailable.
        }

        string ver = ReadBundledVersionLabel();
        return new ReleaseOption
        {
            Id = "bundled",
            TagName = ver,
            DisplayTitle = $"Bundled Offline Package ({ver})",
            TargetGameVersion = "Schedule I v0.4.7f12",
            SummaryNotes = "Built into this setup executable. Works offline with no download.",
            AssetSizeBytes = payloadBytes,
            IsBundledFallback = true
        };
    }

    public static Stream OpenEmbeddedPayloadStream()
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedPayloadResource)
            ?? throw new InvalidOperationException("Embedded offline payload is missing from this installer executable.");
    }

    /// <summary>Loads GitHub releases newest-first, appending the bundled offline option when present.</summary>
    public async Task<(IReadOnlyList<ReleaseOption> Options, string StatusMessage)> FetchVersionsAsync(CancellationToken ct = default)
    {
        var results = new List<ReleaseOption>();
        string statusMessage;

        try
        {
            using HttpResponseMessage response = await _http.GetAsync(ReleasesApiUrl, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                statusMessage = $"GitHub API returned {(int)response.StatusCode}. Using offline bundled version.";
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

                    (string? assetName, string? downloadUrl, long assetSize) = PickPayloadAsset(release);
                    if (downloadUrl is null || assetName is null)
                    {
                        continue;
                    }

                    string tag = TryGetString(release, "tag_name") ?? "unknown";
                    string name = TryGetString(release, "name") ?? tag;
                    string body = TryGetString(release, "body") ?? string.Empty;
                    bool prerelease = TryGetBool(release, "prerelease");
                    DateTimeOffset? published = TryGetDate(release, "published_at");

                    bool isLatest = !latestAssigned && !prerelease;
                    if (isLatest)
                    {
                        latestAssigned = true;
                    }

                    string targetGame = ExtractTargetGameVersion(name, body);
                    string prefix = isLatest ? "Latest: " : prerelease ? "Pre-release: " : "";
                    string dateLabel = published.HasValue ? $" · {published.Value:yyyy-MM-dd}" : "";
                    string sizeLabel = assetSize > 0 ? $" · {assetSize / (1024d * 1024d):0.0} MB" : "";

                    results.Add(new ReleaseOption
                    {
                        Id = $"gh:{tag}",
                        TagName = tag,
                        DisplayTitle = $"{prefix}{name} [{targetGame}]{dateLabel}{sizeLabel}",
                        TargetGameVersion = targetGame,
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
                    ? $"Loaded {results.Count} GitHub release(s) from {RepoOwner}/{RepoName}."
                    : $"No downloadable releases found yet on {RepoOwner}/{RepoName}. Using bundled fallback.";
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            statusMessage = $"Offline or GitHub unreachable ({ex.Message}). Using bundled version.";
        }

        if (CreateBundledFallbackOption() is { } fallback)
        {
            results.Add(fallback);
        }

        return (results, statusMessage);
    }

    /// <summary>Downloads a selected GitHub release payload zip into local cache, reusing exact-size cached archives.</summary>
    public async Task<string> DownloadReleaseAssetAsync(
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
        string cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HylandUnderworld", "SetupCache", safeTag);
        Directory.CreateDirectory(cacheDir);
        string targetPath = Path.Combine(cacheDir, fileName);

        if (File.Exists(targetPath) && option.AssetSizeBytes > 0)
        {
            var info = new FileInfo(targetPath);
            if (info.Length == option.AssetSizeBytes)
            {
                progress?.Report(new InstallProgressUpdate
                {
                    Percent = 15,
                    StatusText = $"Using cached package {fileName}",
                    LogLine = $"Using verified cached release archive: {targetPath}"
                });
                return targetPath;
            }
        }

        string partPath = targetPath + ".part";
        progress?.Report(new InstallProgressUpdate
        {
            Percent = 2,
            StatusText = $"Downloading {option.TagName}...",
            LogLine = $"Downloading {option.DownloadUrl} -> {targetPath}"
        });

        using var downloadClient = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        downloadClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HylandUnderworld-Setup", "1.0"));

        using HttpResponseMessage response = await downloadClient.GetAsync(option.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? option.AssetSizeBytes;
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

                int pct = totalBytes > 0 ? (int)Math.Clamp(received * 20 / totalBytes, 2, 20) : 10;
                if (pct != lastReportedPct)
                {
                    lastReportedPct = pct;
                    string mbDone = $"{received / (1024d * 1024d):0.1}";
                    string mbTotal = totalBytes > 0 ? $" / {totalBytes / (1024d * 1024d):0.1} MB" : " MB";
                    progress?.Report(new InstallProgressUpdate
                    {
                        Percent = pct,
                        StatusText = $"Downloading {fileName}: {mbDone}{mbTotal}"
                    });
                }
            }
        }

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }

        File.Move(partPath, targetPath);
        progress?.Report(new InstallProgressUpdate
        {
            Percent = 20,
            StatusText = $"Downloaded {fileName}",
            LogLine = $"Download complete ({new FileInfo(targetPath).Length / (1024d * 1024d):0.1} MB)."
        });
        return targetPath;
    }

    private static (string? Name, string? Url, long Size) PickPayloadAsset(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return (null, null, 0);
        }

        string? fallbackName = null;
        string? fallbackUrl = null;
        long fallbackSize = 0;

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = TryGetString(asset, "name");
            string? url = TryGetString(asset, "browser_download_url");
            long size = TryGetLong(asset, "size");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.Contains("Payload", StringComparison.OrdinalIgnoreCase))
            {
                return (name, url, size);
            }

            if (fallbackUrl is null)
            {
                fallbackName = name;
                fallbackUrl = url;
                fallbackSize = size;
            }
        }

        return (fallbackName, fallbackUrl, fallbackSize);
    }

    private static string ExtractTargetGameVersion(string name, string body)
    {
        Match match = GameVersionRegex.Match(name + "\n" + body);
        return match.Success ? $"Schedule I v{match.Groups[1].Value}" : "Schedule I v0.4.7";
    }

    private static string CondenseReleaseNotes(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "No release notes provided.";
        }

        var lines = body
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith('#'))
            .Take(3);
        string joined = string.Join(" · ", lines);
        return joined.Length > 200 ? joined[..197] + "..." : joined;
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
