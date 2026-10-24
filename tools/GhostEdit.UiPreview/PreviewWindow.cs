using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Application = System.Windows.Application;
using GhostEdit.App;
using GhostEdit.App.Configuration;
using GhostEdit.App.Platform;
using GhostEdit.App.Views;
using GhostEdit.Core.Text;

namespace GhostEdit.UiPreview;

internal sealed class PreviewWindow : Window
{
    private readonly SettingsStore _store;
    private readonly GlobalHotkeyService _hotkey;
    private SettingsWindow? _settingsWindow;
    private CorrectionFloater? _floater;
    private Forms.ContextMenuStrip? _trayMenuPreview;
    private System.Drawing.Icon? _previewTrayIcon;
    private readonly string? _capturePath;
    private readonly string _capturePage;

    public PreviewWindow(SettingsStore store, GlobalHotkeyService hotkey, string? capturePath = null, string capturePage = "general")
    {
        _store = store;
        _hotkey = hotkey;
        _capturePath = capturePath;
        _capturePage = capturePage;
        Title = "GhostEdit — Developer UI Preview";
        Width = 560;
        Height = 640;
        MinWidth = 480;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(243, 244, 247));

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = "GhostEdit UI preview",
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(38, 40, 50)),
        });
        root.Children.Add(new TextBlock
        {
            Text = "Development-only preview. It uses temporary settings and synthetic text; no provider requests, startup registration, or system tray icon/config changes are made.",
            Margin = new Thickness(0, 8, 0, 20),
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 103, 113)),
        });

        var settings = new Button { Content = "Open Settings window", Height = 42, Margin = new Thickness(0, 0, 0, 12) };
        settings.Click += (_, _) => OpenSettings();
        root.Children.Add(settings);
        root.Children.Add(new TextBlock
        {
            Text = "Floater demonstrations (synthetic, no AI request):",
            Margin = new Thickness(0, 0, 0, 8),
            FontWeight = FontWeights.Medium,
        });
        root.Children.Add(StateButton("Loading (sustained)", ShowLoading));
        root.Children.Add(StateButton("Quick response transition", ShowQuickResponse));
        root.Children.Add(StateButton("No changes", ShowUnchanged));
        root.Children.Add(StateButton("Corrected text and diff", ShowEdited));
        root.Children.Add(StateButton("Long multi-line diff", ShowLongEdited));
        root.Children.Add(StateButton("Failure", ShowError));
        var trayMenuButton = new Button { Content = "Show tray menu preview", Height = 38, Margin = new Thickness(0, 0, 0, 7) };
        trayMenuButton.Click += (_, _) => ShowTrayMenuPreview(trayMenuButton);
        root.Children.Add(trayMenuButton);

        Content = root;
        Closed += (_, _) =>
        {
            _floater?.Close();
            _settingsWindow?.Close();
            _trayMenuPreview?.Dispose();
            _previewTrayIcon?.Dispose();
        };
        if (_capturePath is not null)
            Loaded += async (_, _) => await CaptureSettingsAsync();
    }

    private static Button StateButton(string title, Action show)
    {
        var button = new Button { Content = title, Height = 38, Margin = new Thickness(0, 0, 0, 7) };
        button.Click += (_, _) => show();
        return button;
    }

    private SettingsWindow OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return _settingsWindow;
        }

        _settingsWindow = new SettingsWindow(_store, _hotkey, _store.Load(), static _ => { }, previewOnly: true);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        return _settingsWindow;
    }

    private async Task CaptureSettingsAsync()
    {
        try
        {
            var settings = OpenSettings();
            settings.SelectPreviewPage(_capturePage);
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            await Task.Delay(500);
            settings.UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(settings);
            var bitmap = new RenderTargetBitmap(
                Math.Max(1, (int)Math.Ceiling(settings.ActualWidth * dpi.DpiScaleX)),
                Math.Max(1, (int)Math.Ceiling(settings.ActualHeight * dpi.DpiScaleY)),
                96 * dpi.DpiScaleX,
                96 * dpi.DpiScaleY,
                PixelFormats.Pbgra32);
            bitmap.Render(settings);
            Directory.CreateDirectory(Path.GetDirectoryName(_capturePath!)!);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            await using var file = File.Create(_capturePath!);
            encoder.Save(file);
        }
        catch (Exception ex)
        {
            await File.WriteAllTextAsync(_capturePath! + ".error.txt", ex.ToString());
        }
        finally
        {
            Application.Current.Shutdown();
        }
    }

    private CorrectionFloater NewFloater()
    {
        _floater?.Close();
        var floater = new CorrectionFloater(0.42);
        _floater = floater;
        floater.Closed += (_, _) =>
        {
            if (ReferenceEquals(_floater, floater)) _floater = null;
        };
        return floater;
    }

    private void ShowLoading() => NewFloater().ShowLoading(new SelectedText("Synthetic selection", null), static () => { });

    private async void ShowQuickResponse()
    {
        var floater = NewFloater();
        floater.ShowLoading(new SelectedText("Synthetic selection", null), static () => { });
        await Task.Delay(750);
        if (!floater.IsVisible) return;
        const string original = "Ths quick brown fox jumps over the lazy dog.";
        const string corrected = "The quick brown fox jumps over a lazy dog.";
        floater.ShowEdited(corrected, TextDiff.Create(original, corrected));
    }

    private void ShowTrayMenuPreview(Button anchor)
    {
        if (_trayMenuPreview is null)
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "ghostedit.ico");
            _previewTrayIcon = File.Exists(iconPath)
                ? new System.Drawing.Icon(iconPath)
                : (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
            _trayMenuPreview = TrayController.CreateContextMenu(
                _previewTrayIcon,
                () => OpenSettings(),
                Close,
                dark: false);
        }

        var screenPoint = anchor.PointToScreen(new Point(0, anchor.ActualHeight));
        _trayMenuPreview.Show(new System.Drawing.Point((int)screenPoint.X, (int)screenPoint.Y));
    }

    private void ShowUnchanged()
    {
        var floater = NewFloater();
        floater.ShowUnchanged();
    }

    private void ShowEdited()
    {
        const string original = "Ths quick brown fox jumps over the lazy dog.";
        const string corrected = "The quick brown fox jumps over a lazy dog.";
        var floater = NewFloater();
        floater.ShowEdited(corrected, TextDiff.Create(original, corrected));
    }

    private void ShowLongEdited()
    {
        var original = string.Join("\n", Enumerable.Range(1, 48).Select(index => $"Line {index}: This sentense has a speling eror."));
        var corrected = string.Join("\n", Enumerable.Range(1, 48).Select(index => $"Line {index}: This sentence has a spelling error."));
        var floater = NewFloater();
        floater.ShowEdited(corrected, TextDiff.Create(original, corrected));
    }

    private void ShowError()
    {
        var floater = NewFloater();
        floater.ShowError("Synthetic preview error. No request was sent.");
    }
}
