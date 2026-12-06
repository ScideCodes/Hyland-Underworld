namespace HylandUnderworld.Installer.Models;

/// <summary>Ordered installation stages executed sequentially by the installer.</summary>
public enum InstallPhase
{
    CoreLoader = 1,
    S1ApiFramework = 2,
    ModPackage = 3
}

/// <summary>Selectable mod release entry shown in the version selector (GitHub release or bundled offline archive).</summary>
public sealed class ReleaseOption
{
    public string Id { get; init; } = string.Empty;
    public string TagName { get; init; } = string.Empty;
    public string DisplayTitle { get; init; } = string.Empty;
    public string TargetGameVersion { get; init; } = "Schedule I v0.4.7f12";
    public string MelonLoaderVersion { get; init; } = "0.7.3";
    public string DotNetRuntimeVersion { get; init; } = "6.0.36";
    public string S1ApiVersion { get; init; } = "3.2.4";
    public string? MelonLoaderUrl { get; init; }
    public string? DotNetRuntimeUrl { get; init; }
    public string SummaryNotes { get; init; } = string.Empty;
    public string? DownloadUrl { get; init; }
    public string? AssetName { get; init; }
    public long AssetSizeBytes { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public bool IsLatest { get; init; }
    public bool IsPrerelease { get; init; }
    public bool IsBundledFallback { get; init; }

    public string SizeLabel => AssetSizeBytes > 0
        ? $"{AssetSizeBytes / (1024d * 1024d):0.0} MB"
        : "Size unknown";

    public override string ToString() => DisplayTitle;
}

/// <summary>Preview row explaining what component installs to which exact destination path.</summary>
public sealed class StagePreviewItem
{
    public InstallPhase Phase { get; init; }
    public string StepLabel { get; init; } = string.Empty;
    public string ComponentName { get; init; } = string.Empty;
    public string DestinationSummary { get; init; } = string.Empty;
    public string DetailNote { get; init; } = string.Empty;
}

/// <summary>Computed installation plan shown before modifying any files on disk.</summary>
public sealed class InstallPlan
{
    public required string GameDir { get; init; }
    public required ReleaseOption Release { get; init; }
    public required IReadOnlyList<StagePreviewItem> Stages { get; init; }
    public required string SavesPathNote { get; init; }
}

/// <summary>Progress update reported during download, installation, or uninstall.</summary>
public sealed class InstallProgressUpdate
{
    public InstallPhase? ActivePhase { get; init; }
    public int Percent { get; init; }
    public string StatusText { get; init; } = string.Empty;
    public string? LogLine { get; init; }
}

/// <summary>Recorded installation state written to UserData\HylandUnderworld.install.json.</summary>
public sealed class InstallReceipt
{
    public string ModVersion { get; set; } = string.Empty;
    public string ReleaseTag { get; set; } = string.Empty;
    public string TargetGameVersion { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string ModDllSha256 { get; set; } = string.Empty;
    public DateTimeOffset InstalledAtUtc { get; set; }
    public List<string> InstalledRelativePaths { get; set; } = new();
}

/// <summary>Metadata embedded inside release payload archives (MANIFEST.json).</summary>
public sealed class PackageManifest
{
    public string ModVersion { get; set; } = string.Empty;
    public string GameVersion { get; set; } = string.Empty;
    public string MelonLoaderVersion { get; set; } = "0.7.3";
    public string DotNetRuntimeVersion { get; set; } = "6.0.36";
    public string S1ApiVersion { get; set; } = "3.2.4";
    public string? MelonLoaderUrl { get; set; }
    public string? DotNetRuntimeUrl { get; set; }
    public string ModSha256 { get; set; } = string.Empty;
}

/// <summary>Summary returned once installation completes cleanly.</summary>
public sealed class InstallResult
{
    public required string ModVersion { get; init; }
    public required string GameDir { get; init; }
    public required int CoreFilesCount { get; init; }
    public required int FrameworkFilesCount { get; init; }
    public required int ModFilesCount { get; init; }
    public required string ModSha256 { get; init; }
    public required string HostFxrOverride { get; init; }
}
