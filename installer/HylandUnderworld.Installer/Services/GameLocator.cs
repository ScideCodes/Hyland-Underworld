using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HylandUnderworld.Installer.Services;

/// <summary>Discovers Steam installations of Schedule I and checks existing mod state.</summary>
public static class GameLocator
{
    private const string GameExeName = "Schedule I.exe";
    private const string GameProcessName = "Schedule I";

    private static readonly Regex LibraryPathRegex = new(
        @"""path""\s+""([^""]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string DefaultSavesNote =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
            "TVGS", "Schedule I", "Saves");

    /// <summary>Searches Steam registry keys and libraryfolders.vdf for Schedule I.exe.</summary>
    public static string? DetectScheduleIGameDir()
    {
        var steamRoots = new List<string>();
        ReadSteamRegistryRoots(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", steamRoots);
        ReadSteamRegistryRoots(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", steamRoots);
        ReadSteamRegistryRoots(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Valve\Steam", steamRoots);

        var libraryRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in steamRoots)
        {
            if (Directory.Exists(root))
            {
                libraryRoots.Add(root);
            }

            string vdfPath = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdfPath))
            {
                continue;
            }

            try
            {
                string raw = File.ReadAllText(vdfPath);
                foreach (Match match in LibraryPathRegex.Matches(raw))
                {
                    string lib = match.Groups[1].Value.Replace(@"\\", @"\").Trim();
                    if (!string.IsNullOrWhiteSpace(lib))
                    {
                        libraryRoots.Add(lib);
                    }
                }
            }
            catch
            {
                // Ignore malformed VDF entries and keep checking other libraries.
            }
        }

        foreach (string lib in libraryRoots)
        {
            string candidate = Path.Combine(lib, "steamapps", "common", "Schedule I");
            if (IsValidGameDir(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    public static bool IsValidGameDir(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return File.Exists(Path.Combine(path.Trim(), GameExeName));
        }
        catch
        {
            return false;
        }
    }

    public static bool IsGameRunning()
    {
        try
        {
            return Process.GetProcessesByName(GameProcessName).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool HasModOrLoaderFiles(string? gameDir)
    {
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
        {
            return false;
        }

        return File.Exists(Path.Combine(gameDir, "version.dll"))
            || Directory.Exists(Path.Combine(gameDir, "MelonLoader"))
            || File.Exists(Path.Combine(gameDir, "Mods", "HylandUnderworld.dll"))
            || File.Exists(Path.Combine(gameDir, "Plugins", "S1APILoader.MelonLoader.dll"));
    }

    private static void ReadSteamRegistryRoots(
        RegistryHive hive,
        RegistryView view,
        string subKey,
        List<string> results)
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
            using RegistryKey? key = baseKey.OpenSubKey(subKey);
            if (key is null)
            {
                return;
            }

            foreach (string valueName in new[] { "SteamPath", "InstallPath" })
            {
                if (key.GetValue(valueName) is string raw && !string.IsNullOrWhiteSpace(raw))
                {
                    results.Add(raw.Replace('/', '\\').Trim());
                }
            }
        }
        catch
        {
            // Registry key missing on this machine/hive.
        }
    }
}
