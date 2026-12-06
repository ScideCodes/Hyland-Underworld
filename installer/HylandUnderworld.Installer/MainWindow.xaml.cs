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

/// <summary>Main installer window presenting version selection, staged path previews, and execution logs.</summary>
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

        AppendLog($"Saves folder (untouched): {GameLocator.DefaultSavesNote}");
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
        ReleaseFeedStatusText.Text = "Checking GitHub Releases...";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource("TextMuted");

        (IReadOnlyList<ReleaseOption> options, string msg) = await _releaseService.FetchVersionsAsync().ConfigureAwait(true);
        VersionComboBox.ItemsSource = options;
        if (options.Count > 0)
        {
            VersionComboBox.SelectedIndex = 0;
        }

        ReleaseFeedStatusText.Text = options.Any(o => !o.IsBundledFallback)
            ? $"{options.Count(o => !o.IsBundledFallback)} GitHub release(s) + offline fallback"
            : "Offline fallback ready";
        ReleaseFeedStatusText.Foreground = (Brush)FindResource(options.Any(o => !o.IsBundledFallback) ? "StatusGood" : "AccentAmber");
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
            GameDirStatusText.Text = "Schedule I.exe verified";
            GameDirStatusText.Foreground = (Brush)FindResource("StatusGood");
        }
        else
        {
            GameDirStatusText.Text = string.IsNullOrWhiteSpace(path)
                ? "Select your Schedule I folder"
                : "Schedule I.exe not found here";
            GameDirStatusText.Foreground = (Brush)FindResource("StatusError");
        }

        InstallReceipt? receipt = valid ? InstallerEngine.TryReadReceipt(path) : null;
        bool hasAnyModFiles = valid && GameLocator.HasModOrLoaderFiles(path);

        if (receipt is not null)
        {
            InstalledBadgeText.Text = $"{receipt.ModVersion} ({receipt.TargetGameVersion})";
            InstalledBadgeText.Foreground = (Brush)FindResource("StatusGood");
        }
        else if (hasAnyModFiles)
        {
            InstalledBadgeText.Text = "Installed (no receipt)";
            InstalledBadgeText.Foreground = (Brush)FindResource("AccentAmber");
        }
        else if (valid)
        {
            InstalledBadgeText.Text = "Not installed";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }
        else
        {
            InstalledBadgeText.Text = "No game selected";
            InstalledBadgeText.Foreground = (Brush)FindResource("TextMuted");
        }

        InstallButton.IsEnabled = !_isBusy && valid && VersionComboBox.SelectedItem is ReleaseOption;
        UninstallButton.IsEnabled = !_isBusy && hasAnyModFiles;
        OpenFolderButton.IsEnabled = !string.IsNullOrWhiteSpace(path) && Directory.Exists(path);

        UpdateInstallPlanPreview();
    }

    private void UpdateInstallPlanPreview()
    {
        string gameDir = string.IsNullOrWhiteSpace(GameDirTextBox.Text) ? "<GameDir>" : GameDirTextBox.Text.Trim();
        ReleaseOption? selected = VersionComboBox.SelectedItem as ReleaseOption;
        if (selected is null)
        {
            return;
        }

        InstallPlan plan = InstallerEngine.BuildPlan(gameDir, selected);
        StagePreviewItem s1 = plan.Stages[0];
        StagePreviewItem s2 = plan.Stages[1];
        StagePreviewItem s3 = plan.Stages[2];

        Stage1TitleText.Text = $"1. {s1.ComponentName}";
        Stage1DestText.Text = $"-> {s1.DestinationSummary.Replace("\n", "  |  ")}";

        Stage2TitleText.Text = $"2. {s2.ComponentName}";
        Stage2DestText.Text = $"-> {s2.DestinationSummary.Replace("\n", "  |  ")}";

        Stage3TitleText.Text = $"3. {s3.ComponentName}";
        Stage3DestText.Text = $"-> {s3.DestinationSummary.Replace("\n", "  |  ")}";

        string sourceLabel = selected.IsBundledFallback ? "Source: Embedded Offline Bundle" : $"Source: GitHub Release ({selected.SizeLabel})";
        ReleaseNotesText.Text = $"{sourceLabel} · {selected.SummaryNotes}";
        InstallButton.IsEnabled = !_isBusy && GameLocator.IsValidGameDir(gameDir);
    }

    private void GameDirTextBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateGameDirStatus();

    private void VersionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateInstallPlanPreview();

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select your Schedule I game folder (containing Schedule I.exe)"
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
            MessageBox.Show(this, "Select a valid Schedule I folder containing Schedule I.exe.", "Invalid Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (GameLocator.IsGameRunning())
        {
            MessageBox.Show(this, "Close Schedule I before installing so DLL files are not locked.", "Game Running", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusyState(true);
        ResetStageChips();
        AppendLog($"--- Installing {release.TagName} to {gameDir} ---");

        var progress = new Progress<InstallProgressUpdate>(ApplyProgressUpdate);
        try
        {
            InstallResult result = await _engine.InstallAsync(gameDir, release, _releaseService, progress).ConfigureAwait(true);
            MarkStageDone(InstallPhase.CoreLoader);
            MarkStageDone(InstallPhase.S1ApiFramework);
            MarkStageDone(InstallPhase.ModPackage);
            ProgressStatusText.Text = $"Installed Hyland Underworld {result.ModVersion}. Ready to launch from Steam.";
            ProgressPercentText.Text = "100%";
            InstallProgressBar.Value = 100;
        }
        catch (Exception ex)
        {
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
            $"Remove MelonLoader, S1API, and Hyland Underworld from:\n{gameDir}\n\nYour save games will NOT be modified.",
            "Confirm Uninstall",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        SetBusyState(true);
        ResetStageChips();
        AppendLog($"--- Uninstalling from {gameDir} ---");

        var progress = new Progress<InstallProgressUpdate>(ApplyProgressUpdate);
        try
        {
            int removed = await _engine.UninstallAsync(gameDir, progress).ConfigureAwait(true);
            ProgressStatusText.Text = removed > 0 ? $"Uninstalled ({removed} items removed)." : "No mod files found.";
            ProgressPercentText.Text = "100%";
            InstallProgressBar.Value = 100;
        }
        catch (Exception ex)
        {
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
        SetChip(Stage1Chip, Stage1ChipText, "PENDING", "BorderHairline", "TextMuted");
        SetChip(Stage2Chip, Stage2ChipText, "PENDING", "BorderHairline", "TextMuted");
        SetChip(Stage3Chip, Stage3ChipText, "PENDING", "BorderHairline", "TextMuted");
    }

    private void UpdateStageChips(InstallPhase active)
    {
        SetPhaseChipState(InstallPhase.CoreLoader, active, Stage1Chip, Stage1ChipText);
        SetPhaseChipState(InstallPhase.S1ApiFramework, active, Stage2Chip, Stage2ChipText);
        SetPhaseChipState(InstallPhase.ModPackage, active, Stage3Chip, Stage3ChipText);
    }

    private void MarkStageDone(InstallPhase phase)
    {
        (Border chip, TextBlock txt) = phase switch
        {
            InstallPhase.CoreLoader => (Stage1Chip, Stage1ChipText),
            InstallPhase.S1ApiFramework => (Stage2Chip, Stage2ChipText),
            _ => (Stage3Chip, Stage3ChipText)
        };
        SetChip(chip, txt, "INSTALLED", "StatusGood", "StatusGood");
    }

    private void SetPhaseChipState(InstallPhase stage, InstallPhase active, Border chip, TextBlock txt)
    {
        if (stage < active)
        {
            SetChip(chip, txt, "INSTALLED", "StatusGood", "StatusGood");
        }
        else if (stage == active)
        {
            SetChip(chip, txt, "INSTALLING", "AccentAmber", "AccentAmber");
        }
        else
        {
            SetChip(chip, txt, "PENDING", "BorderHairline", "TextMuted");
        }
    }

    private void SetChip(Border chip, TextBlock txt, string label, string borderKey, string textKey)
    {
        txt.Text = label;
        txt.Foreground = (Brush)FindResource(textKey);
        chip.BorderBrush = (Brush)FindResource(borderKey);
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
