using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HylandUnderworld.Installer.Models;
using HylandUnderworld.Installer.Services;
using Microsoft.Win32;

namespace HylandUnderworld.Installer;

/// <summary>Main installer window presenting version selection, ordered step statuses, and install actions.</summary>
public partial class MainWindow : Window
{
    private readonly GitHubReleaseService _releaseService = new();
    private readonly InstallerEngine _engine = new();
    private bool _isBusy;
    private bool _isRefreshing;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closing += (_, e) => { if (_isBusy) e.Cancel = true; };
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        => await InitializeAsync();

    private async Task InitializeAsync(bool preview = false)
    {
        string? detected = GameLocator.DetectScheduleIGameDir();
        if (!string.IsNullOrWhiteSpace(detected))
        {
            GameDirTextBox.Text = detected;
        }
        else
        {
            UpdateGameDirStatus();
        }

        AppendLog($"Saves untouched: {GameLocator.DefaultSavesNote}");
        var bundled = GitHubReleaseService.CreateBundledFallbackOption();
        if (bundled is not null)
        {
            VersionComboBox.ItemsSource = new[] { bundled };
            VersionComboBox.SelectedIndex = 0;
            ReleaseFeedStatusText.Text = "Included build · offline ready";
        }
        else if (preview) throw new InvalidOperationException("Preview requires the real bundled installer payload.");
        else await RefreshVersionsAsync().ConfigureAwait(true);
    }

    private async Task RefreshVersionsAsync()
    {
        if (_isBusy || _isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        RefreshVersionsButton.IsEnabled = false;
        UpdateGameDirStatus();
        string? selectedTag = (VersionComboBox.SelectedItem as ReleaseOption)?.TagName;
        ReleaseFeedStatusText.Text = "Checking releases…";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource("TextMuted");

        (IReadOnlyList<ReleaseOption> options, string msg) = await _releaseService.FetchVersionsAsync().ConfigureAwait(true);
        VersionComboBox.ItemsSource = options;
        if (options.Count > 0)
        {
            VersionComboBox.SelectedItem = options.FirstOrDefault(o => o.TagName == selectedTag)
                ?? options.FirstOrDefault(o => o.IsBundledFallback) ?? options[0];
        }

        bool hasRemote = options.Any(o => !o.IsBundledFallback);
        ReleaseFeedStatusText.Text = hasRemote ? "Online releases available" : "Included build · offline ready";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource(hasRemote ? "StatusGood" : "AccentAmber");
        AppendLog(msg);

        _isRefreshing = false;
        RefreshVersionsButton.IsEnabled = !_isBusy;
        UpdateGameDirStatus();
        UpdateInstallPlanPreview();
    }

    private void UpdateGameDirStatus()
    {
        string path = GameDirTextBox.Text.Trim();
        bool valid = GameLocator.IsValidGameDir(path);

        if (valid)
        {
            GameDirStatusText.Text = "Found";
            GameDirStatusText.Foreground = (Brush)FindResource("StatusGood");
        }
        else
        {
            GameDirStatusText.Text = string.IsNullOrWhiteSpace(path) ? "Select folder" : "Schedule I.exe not found";
            GameDirStatusText.Foreground = (Brush)FindResource("StatusError");
        }

        InstallReceipt? receipt = valid ? InstallerEngine.TryReadReceipt(path) : null;
        bool hasAnyModFiles = valid && GameLocator.HasModOrLoaderFiles(path);

        if (receipt is not null)
        {
            string shortVer = receipt.ModVersion.Split('-')[0];
            InstalledBadgeText.Text = $"Installed · v{shortVer}";
            InstalledBadgeText.Foreground = (Brush)FindResource("StatusGood");
        }
        else if (hasAnyModFiles)
        {
            InstalledBadgeText.Text = "EXISTING SETUP";
            InstalledBadgeText.Foreground = (Brush)FindResource("StatusGood");
        }
        else if (valid)
        {
            InstalledBadgeText.Text = "NEW INSTALLATION";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }
        else
        {
            InstalledBadgeText.Text = "SELECT GAME LOCATION";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }

        InstallButton.IsEnabled = !_isBusy && !_isRefreshing && valid && VersionComboBox.SelectedItem is ReleaseOption;
        InstallButton.Content = hasAnyModFiles ? "Install / repair" : "Install mod";
        UninstallButton.IsEnabled = !_isBusy && hasAnyModFiles;
        OpenFolderButton.IsEnabled = !string.IsNullOrWhiteSpace(path) && Directory.Exists(path);

        UpdateInstallPlanPreview();
    }

    private void UpdateInstallPlanPreview()
    {
        if (VersionComboBox.SelectedItem is not ReleaseOption selected)
        {
            return;
        }

        string shortVer = selected.TagName.TrimStart('v').Split('-')[0];
        Stage1TitleText.Text = "MelonLoader + .NET runtime";
        Stage2TitleText.Text = "S1API framework";
        Stage3TitleText.Text = "Hyland Underworld";
        Stage1DetailsText.Text = $"MelonLoader {selected.MelonLoaderVersion} · .NET {selected.DotNetRuntimeVersion}";
        Stage2DetailsText.Text = $"Version {selected.S1ApiVersion} · Mod framework";
        Stage3DetailsText.Text = $"Version {shortVer} · {selected.TargetGameVersion}";
        BuildVersionText.Text = $"VERSION {shortVer}\nBUILD {selected.TagName.Split('-').Last()}";

        string gameDir = GameDirTextBox.Text.Trim();
        InstallButton.IsEnabled = !_isBusy && !_isRefreshing && GameLocator.IsValidGameDir(gameDir);
    }

    private void GameDirTextBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateGameDirStatus();

    private void VersionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateInstallPlanPreview();

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select your Schedule I folder"
        };
        if (Directory.Exists(GameDirTextBox.Text.Trim()))
        {
            dialog.InitialDirectory = GameDirTextBox.Text.Trim();
        }

        if (dialog.ShowDialog(this) == true)
        {
            GameDirTextBox.Text = dialog.FolderName;
        }
    }

    private async void RefreshVersionsButton_Click(object sender, RoutedEventArgs e) =>
        await RefreshVersionsAsync().ConfigureAwait(true);

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        string dir = GameDirTextBox.Text.Trim();
        if (Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || VersionComboBox.SelectedItem is not ReleaseOption release)
        {
            return;
        }

        string gameDir = GameDirTextBox.Text.Trim();
        if (!GameLocator.IsValidGameDir(gameDir))
        {
            MessageBox.Show(this, "Select your Schedule I folder (containing Schedule I.exe).", "Folder Needed", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (GameLocator.IsGameRunning())
        {
            MessageBox.Show(this, "Close Schedule I before installing.", "Game Running", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusyState(true);
        HeadingText.Text = "Installing Hyland Underworld";
        SubtitleText.Text = "Keep setup open while your files are prepared.";
        ProgressStatusText.Foreground = (Brush)FindResource("TextPrimary");
        ResetStageChips();
        AppendLog($"Installing {release.TagName} -> {gameDir}");

        var progress = new Progress<InstallProgressUpdate>(ApplyProgressUpdate);
        try
        {
            InstallResult result = await _engine.InstallAsync(gameDir, release, _releaseService, progress).ConfigureAwait(true);
            MarkStageDone(InstallPhase.CoreLoader);
            MarkStageDone(InstallPhase.S1ApiFramework);
            MarkStageDone(InstallPhase.ModPackage);
            ProgressStatusText.Text = "Done! Launch Schedule I from Steam.";
            ProgressPercentText.Text = "100%";
            InstallProgressBar.Value = 100;
            HeadingText.Text = "You’re ready to play";
            SubtitleText.Text = "Launch Schedule I from Steam. Enjoy Hyland.";
        }
        catch (Exception ex)
        {
            DetailsExpander.IsExpanded = true;
            ProgressStatusText.Text = $"Install failed: {ex.Message}";
            ProgressStatusText.Foreground = (Brush)FindResource("StatusError");
            HeadingText.Text = "Installation needs attention";
            SubtitleText.Text = "Review the activity log, then try again.";
            AppendLog($"ERROR: {ex.Message}");
        }
        finally
        {
            SetBusyState(false);
            UpdateGameDirStatus();
        }
    }

    private async void UninstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string gameDir = GameDirTextBox.Text.Trim();
        MessageBoxResult confirm = MessageBox.Show(
            this,
            $"Remove MelonLoader, S1API, and Hyland Underworld from:\n{gameDir}\n\nYour saves will NOT be touched.",
            "Confirm Uninstall",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        SetBusyState(true);
        HeadingText.Text = "Removing the mod setup";
        SubtitleText.Text = "Your saved games will stay in place.";
        ProgressStatusText.Foreground = (Brush)FindResource("TextPrimary");
        ResetStageChips();
        AppendLog($"Uninstalling from {gameDir}");

        var progress = new Progress<InstallProgressUpdate>(ApplyProgressUpdate);
        try
        {
            int removed = await _engine.UninstallAsync(gameDir, progress).ConfigureAwait(true);
            ProgressStatusText.Text = removed > 0 ? $"Uninstalled ({removed} items removed)." : "Nothing to remove.";
            ProgressPercentText.Text = "100%";
            InstallProgressBar.Value = 100;
            HeadingText.Text = "Mod setup removed";
            SubtitleText.Text = "Your saved games are still available.";
        }
        catch (Exception ex)
        {
            DetailsExpander.IsExpanded = true;
            ProgressStatusText.Text = $"Uninstall failed: {ex.Message}";
            HeadingText.Text = "Uninstall needs attention";
            SubtitleText.Text = "Review the activity log, then try again.";
            ProgressStatusText.Foreground = (Brush)FindResource("StatusError");
            AppendLog($"ERROR: {ex.Message}");
        }
        finally
        {
            SetBusyState(false);
            UpdateGameDirStatus();
        }
    }

    private void ApplyProgressUpdate(InstallProgressUpdate update)
    {
        InstallProgressBar.Value = update.Percent;
        ProgressPercentText.Text = $"{update.Percent}%";
        if (!string.IsNullOrWhiteSpace(update.StatusText))
        {
            ProgressStatusText.Text = update.StatusText;
        }

        if (!string.IsNullOrWhiteSpace(update.LogLine))
        {
            AppendLog(update.LogLine);
        }

        if (update.ActivePhase is { } active)
        {
            UpdateStageChips(active);
        }
    }

    private void SetBusyState(bool busy)
    {
        _isBusy = busy;
        GameDirTextBox.IsEnabled = !busy;
        BrowseButton.IsEnabled = !busy;
        VersionComboBox.IsEnabled = !busy;
        RefreshVersionsButton.IsEnabled = !busy;
        InstallButton.IsEnabled = !busy;
        UninstallButton.IsEnabled = !busy;
        CloseButton.IsEnabled = !busy;
    }

    private void ResetStageChips()
    {
        SetChip(Stage1ChipText, "Ready", "TextMuted");
        SetChip(Stage2ChipText, "Ready", "TextMuted");
        SetChip(Stage3ChipText, "Ready", "TextMuted");
    }

    private void UpdateStageChips(InstallPhase active)
    {
        SetPhaseChipState(InstallPhase.CoreLoader, active, Stage1ChipText);
        SetPhaseChipState(InstallPhase.S1ApiFramework, active, Stage2ChipText);
        SetPhaseChipState(InstallPhase.ModPackage, active, Stage3ChipText);
    }

    private void MarkStageDone(InstallPhase phase)
    {
        TextBlock txt = phase switch
        {
            InstallPhase.CoreLoader => Stage1ChipText,
            InstallPhase.S1ApiFramework => Stage2ChipText,
            _ => Stage3ChipText
        };
        SetChip(txt, "Done", "StatusGood");
    }

    private void SetPhaseChipState(InstallPhase stage, InstallPhase active, TextBlock txt)
    {
        if (stage < active)
        {
            SetChip(txt, "Done", "StatusGood");
        }
        else if (stage == active)
        {
            SetChip(txt, "Installing…", "AccentRed");
        }
        else
        {
            SetChip(txt, "Ready", "TextMuted");
        }
    }

    private void SetChip(TextBlock txt, string label, string textKey)
    {
        txt.Text = label;
        txt.Foreground = (Brush)FindResource(textKey);
    }

    private void AppendLog(string line)
    {
        LogTextBox.AppendText(line + Environment.NewLine);
        LogTextBox.ScrollToEnd();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    // Render WPF content without Show(), a desktop capture, focus, or installation side effects.
    internal async Task RenderPreviewAsync(string outPath, string state)
    {
        await InitializeAsync(preview: true);
        switch (state)
        {
            case "ready": break;
            case "progress":
                SetBusyState(true);
                HeadingText.Text = "Installing Hyland Underworld";
                SubtitleText.Text = "Keep setup open while your files are prepared.";
                ApplyProgressUpdate(new InstallProgressUpdate { Percent = 57, ActivePhase = InstallPhase.S1ApiFramework, StatusText = "Installing S1API framework…" });
                if (InstallButton.IsEnabled || CloseButton.IsEnabled) throw new InvalidOperationException("Busy actions were not disabled.");
                break;
            case "success":
                foreach (InstallPhase phase in Enum.GetValues<InstallPhase>()) MarkStageDone(phase);
                HeadingText.Text = "You’re ready to play";
                SubtitleText.Text = "Launch Schedule I from Steam. Enjoy Hyland.";
                ApplyProgressUpdate(new InstallProgressUpdate { Percent = 100, StatusText = "Installation complete. Your saves are unchanged." });
                break;
            case "error":
                HeadingText.Text = "Installation needs attention";
                SubtitleText.Text = "Review the activity log, then try again.";
                ProgressStatusText.Text = "Couldn’t write a required file. Close Schedule I and try again.";
                ProgressStatusText.Foreground = (Brush)FindResource("StatusError");
                AppendLog("Preview: file access failure. No installation was attempted.");
                DetailsExpander.IsExpanded = true;
                break;
            case "invalid":
                GameDirTextBox.Text = "C:\\Select your Schedule I folder";
                if (InstallButton.IsEnabled) throw new InvalidOperationException("Invalid folder allowed installation.");
                break;
            default: throw new ArgumentException("Unknown preview state: " + state);
        }
        await Dispatcher.Yield(DispatcherPriority.Render);
        var target = (FrameworkElement)Content;
        int w = (int)Width, h = (int)Height;
        target.Measure(new Size(w, h));
        target.Arrange(new Rect(0, 0, w, h));
        target.UpdateLayout();
        var actionBounds = InstallButton.TransformToAncestor(target).TransformBounds(new Rect(InstallButton.RenderSize));
        if (actionBounds.Bottom > h || actionBounds.Right > w || InstallButton.ActualHeight < 40)
            throw new InvalidOperationException("Primary action is clipped or too small.");
        if (IsVisible) throw new InvalidOperationException("Preview must never show an OS window.");
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(target);

        string? dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
        {
            encoder.Save(fs);
        }

    }
}
