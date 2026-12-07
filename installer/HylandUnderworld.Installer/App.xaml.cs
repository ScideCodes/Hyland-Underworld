using System.Runtime.InteropServices;
using System.IO;
using System.Windows;
using HylandUnderworld.Installer.Models;
using HylandUnderworld.Installer.Services;

namespace HylandUnderworld.Installer;

/// <summary>Handles CLI automation flags (--install, --uninstall, --list-versions, --screenshot) or launches the GUI wizard.</summary>
public partial class App : Application
{
    private const uint AttachParentProcess = 0xFFFFFFFF;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint dwProcessId);

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string[] args = e.Args;
        string? screenshotOut = GetArgValue(args, "--screenshot");
        if (screenshotOut is not null)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var preview = new MainWindow();
                await preview.RenderPreviewAsync(screenshotOut, GetArgValue(args, "--preview-state") ?? "ready");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(screenshotOut + ".error.txt", ex.ToString());
                Shutdown(4);
            }
            return;
        }
        if (args.Length == 0 || HasFlag(args, "--gui"))
        {
            LaunchGui();
            return;
        }

        if (!Console.IsOutputRedirected)
        {
            AttachConsole(AttachParentProcess);
        }

        int exitCode = await RunCliAsync(args).ConfigureAwait(true);
        Shutdown(exitCode);
    }

    private void LaunchGui()
    {
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private static async Task<int> RunCliAsync(string[] args)
    {
        bool quiet = HasFlag(args, "--quiet") || HasFlag(args, "-q");
        bool doList = HasFlag(args, "--list-versions");
        bool doUninstall = HasFlag(args, "--uninstall");
        bool doInstall = HasFlag(args, "--install");
        string? gameDir = GetArgValue(args, "--game-dir");
        string? requestedVersion = GetArgValue(args, "--version");

        if (!doList && !doUninstall && !doInstall)
        {
            PrintUsage();
            return 1;
        }

        var releaseService = new GitHubReleaseService();
        if (doList)
        {
            (IReadOnlyList<ReleaseOption> options, string msg) = await releaseService.FetchVersionsAsync();
            Console.WriteLine(msg);
            foreach (ReleaseOption opt in options)
            {
                string kind = opt.IsBundledFallback ? "bundled" : (opt.IsLatest ? "latest" : "release");
                Console.WriteLine($"  [{kind}] tag={opt.TagName} | {opt.DisplayTitle}");
            }
            return 0;
        }

        gameDir ??= GameLocator.DetectScheduleIGameDir();
        if (string.IsNullOrWhiteSpace(gameDir) || !GameLocator.IsValidGameDir(gameDir))
        {
            Console.Error.WriteLine("ERROR: Could not locate Schedule I. Pass --game-dir \"<path to Schedule I>\".");
            return 2;
        }

        var engine = new InstallerEngine();
        var progress = new Progress<InstallProgressUpdate>(u =>
        {
            if (!quiet && !string.IsNullOrWhiteSpace(u.LogLine))
            {
                Console.WriteLine(u.LogLine);
            }
        });

        try
        {
            if (doUninstall)
            {
                Console.WriteLine($"Uninstalling Hyland Underworld from: {gameDir}");
                int removed = await engine.UninstallAsync(gameDir, progress);
                Console.WriteLine($"Done. Removed {removed} items. Saves preserved at: {GameLocator.DefaultSavesNote}");
                return 0;
            }

            (IReadOnlyList<ReleaseOption> versions, string fetchMsg) = await releaseService.FetchVersionsAsync();
            if (!quiet)
            {
                Console.WriteLine(fetchMsg);
            }

            ReleaseOption? chosen = SelectVersion(versions, requestedVersion);
            if (chosen is null)
            {
                Console.Error.WriteLine($"ERROR: Requested version '{requestedVersion}' was not found.");
                return 3;
            }

            InstallPlan plan = InstallerEngine.BuildPlan(gameDir, chosen);
            if (!quiet)
            {
                Console.WriteLine($"Target folder: {plan.GameDir}");
                Console.WriteLine($"Selected package: {chosen.DisplayTitle}");
                foreach (StagePreviewItem s in plan.Stages)
                {
                    Console.WriteLine($"  {s.StepLabel}: {s.ComponentName}");
                    Console.WriteLine($"    -> {s.DestinationSummary.Replace("\n", " | ")}");
                }
            }

            InstallResult result = await engine.InstallAsync(gameDir, chosen, releaseService, progress);
            Console.WriteLine(
                $"SUCCESS: Installed {result.ModVersion} to {result.GameDir} " +
                $"(Core={result.CoreFilesCount}, S1API={result.FrameworkFilesCount}, Mod={result.ModFilesCount}, SHA256={result.ModSha256})");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: {ex.Message}");
            return 4;
        }
    }

    private static ReleaseOption? SelectVersion(IReadOnlyList<ReleaseOption> versions, string? requested)
    {
        if (versions.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(requested) || requested.Equals("latest", StringComparison.OrdinalIgnoreCase))
        {
            return versions.FirstOrDefault(v => v.IsLatest) ?? versions[0];
        }

        if (requested.Equals("bundled", StringComparison.OrdinalIgnoreCase))
        {
            return versions.FirstOrDefault(v => v.IsBundledFallback);
        }

        return versions.FirstOrDefault(v =>
            v.TagName.Equals(requested, StringComparison.OrdinalIgnoreCase)
            || v.Id.Equals(requested, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasFlag(string[] args, string flag) =>
        args.Any(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));

    private static string? GetArgValue(string[] args, string key)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        string prefix = key + "=";
        string? eq = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return eq is null ? null : eq[prefix.Length..];
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Hyland Underworld Setup");
        Console.WriteLine("  --install [--game-dir <path>] [--version <tag|latest|bundled>] [--quiet]");
        Console.WriteLine("  --uninstall [--game-dir <path>] [--quiet]");
        Console.WriteLine("  --list-versions");
    }
}
