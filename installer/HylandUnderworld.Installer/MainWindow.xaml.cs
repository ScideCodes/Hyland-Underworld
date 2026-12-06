using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
    private readonly string? _screenshotOutPath;
    private bool _isBusy;

    public MainWindow(string? screenshotOutPath = null)
    {
        InitializeComponent();
        _screenshotOutPath = screenshotOutPath;
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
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
        await RefreshVersionsAsync().ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(_screenshotOutPath))
        {
            await CaptureScreenshotAndCloseAsync(_screenshotOutPath).ConfigureAwait(true);
        }
    }

    private async Task RefreshVersionsAsync()
    {
        if (_isBusy)
        {
            return;
        }

        RefreshVersionsButton.IsEnabled = false;
        ReleaseFeedStatusText.Text = "Checking online...";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource("TextMuted");

        (IReadOnlyList<ReleaseOption> options, string msg) = await _releaseService.FetchVersionsAsync().ConfigureAwait(true);
        VersionComboBox.ItemsSource = options;
        if (options.Count > 0)
        {
            VersionComboBox.SelectedIndex = 0;
        }

        bool hasRemote = options.Any(o => !o.IsBundledFallback);
        ReleaseFeedStatusText.Text = hasRemote ? "Up to date" : "Offline mode";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource(hasRemote ? "StatusGood" : "AccentAmber");
        AppendLog(msg);

        RefreshVersionsButton.IsEnabled = !_isBusy;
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
            InstalledBadgeText.Text = "Installed";
            InstalledBadgeText.Foreground = (Brush)FindResource("StatusGood");
        }
        else if (valid)
        {
            InstalledBadgeText.Text = "Not Installed";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }
        else
        {
            InstalledBadgeText.Text = "No Folder";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }

        InstallButton.IsEnabled = !_isBusy && valid && VersionComboBox.SelectedItem is ReleaseOption;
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
        Stage1TitleText.Text = $"1. MelonLoader {selected.MelonLoaderVersion} + .NET {selected.DotNetRuntimeVersion} Runtime";
        Stage2TitleText.Text = $"2. S1API Modding Framework ({selected.S1ApiVersion})";
        Stage3TitleText.Text = $"3. Hyland Underworld Mod (v{shortVer})";

        string gameDir = GameDirTextBox.Text.Trim();
        InstallButton.IsEnabled = !_isBusy && GameLocator.IsValidGameDir(gameDir);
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
        }
        catch (Exception ex)
        {
            DetailsExpander.IsExpanded = true;
            ProgressStatusText.Text = $"Install failed: {ex.Message}";
            AppendLog($"ERROR: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Install Failed", MessageBoxButton.OK, MessageBoxImage.Error);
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
        ResetStageChips();
        AppendLog($"Uninstalling from {gameDir}");

        var progress = new Progress<InstallProgressUpdate>(ApplyProgressUpdate);
        try
        {
            int removed = await _engine.UninstallAsync(gameDir, progress).ConfigureAwait(true);
            ProgressStatusText.Text = removed > 0 ? $"Uninstalled ({removed} items removed)." : "Nothing to remove.";
            ProgressPercentText.Text = "100%";
            InstallProgressBar.Value = 100;
        }
        catch (Exception ex)
        {
            DetailsExpander.IsExpanded = true;
            ProgressStatusText.Text = $"Uninstall failed: {ex.Message}";
            AppendLog($"ERROR: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Uninstall Failed", MessageBoxButton.OK, MessageBoxImage.Error);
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
    }

    private void ResetStageChips()
    {
        SetChip(Stage1ChipText, "Waiting", "TextMuted");
        SetChip(Stage2ChipText, "Waiting", "TextMuted");
        SetChip(Stage3ChipText, "Waiting", "TextMuted");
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
            SetChip(txt, "Installing...", "AccentAmber");
        }
        else
        {
            SetChip(txt, "Waiting", "TextMuted");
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

    private async Task CaptureScreenshotAndCloseAsync(string outPath)
    {
        await Dispatcher.Yield(DispatcherPriority.Render);
        await Task.Delay(150).ConfigureAwait(true);

        FrameworkElement target = Content as FrameworkElement ?? this;
        int w = Math.Max(1, (int)Math.Ceiling(target.ActualWidth));
        int h = Math.Max(1, (int)Math.Ceiling(target.ActualHeight));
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

        Close();
    }
}
