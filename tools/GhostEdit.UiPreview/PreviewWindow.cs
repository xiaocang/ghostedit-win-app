using System.IO;
using System.Text.Json;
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
    private readonly string? _resultFixturePath;
    private readonly bool _openServiceSettingsForUiTest;
    private readonly bool _allowModelRefreshInPreview;
    private readonly double _settingsWidth;
    private readonly double _settingsHeight;
    private readonly List<string> _inputDiagnosticLines = [];
    private readonly TextBlock _inputDiagnostics = new()
    {
        Text = "Read-only foreground/input trace: waiting for a floater",
        TextWrapping = TextWrapping.Wrap,
    };
    private readonly ScrollViewer _inputDiagnosticsScroll = new()
    {
        MaxHeight = 104,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Margin = new Thickness(0, 0, 0, 12),
    };

    public PreviewWindow(SettingsStore store, GlobalHotkeyService hotkey, string? capturePath = null, string capturePage = "general", string? resultFixturePath = null, bool openServiceSettingsForUiTest = false, bool allowModelRefreshInPreview = false, double settingsWidth = 900, double settingsHeight = 640)
    {
        _store = store;
        _hotkey = hotkey;
        _capturePath = capturePath;
        _capturePage = capturePage;
        _resultFixturePath = resultFixturePath;
        _openServiceSettingsForUiTest = openServiceSettingsForUiTest;
        _allowModelRefreshInPreview = allowModelRefreshInPreview;
        _settingsWidth = settingsWidth;
        _settingsHeight = settingsHeight;
        System.Windows.Automation.AutomationProperties.SetName(_inputDiagnostics, "Popup input diagnostics");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_inputDiagnostics, "PopupInputDiagnostics");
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
            Text = _allowModelRefreshInPreview
                ? "Development-only preview with temporary settings. The explicit model-refresh option may read a model catalog from the selected CLI; Save, connection tests, correction requests, hotkey registration, and tray changes remain disabled."
                : "Development-only preview. It uses temporary settings and synthetic text; no provider requests, startup registration, or system tray icon/config changes are made.",
            Margin = new Thickness(0, 8, 0, 20),
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 103, 113)),
        });
        _inputDiagnosticsScroll.Content = _inputDiagnostics;
        root.Children.Add(_inputDiagnosticsScroll);

        var languageRow = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 14) };
        languageRow.Children.Add(new TextBlock
        {
            Text = "Preview interface language",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        });
        var languagePicker = new System.Windows.Controls.ComboBox { Width = 145, Height = 32, Margin = new Thickness(0, 0, 8, 0) };
        languagePicker.Items.Add(new ComboBoxItem { Content = "System", Tag = "system" });
        languagePicker.Items.Add(new ComboBoxItem { Content = "简体中文", Tag = "zh-CN" });
        languagePicker.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
        var previewLanguage = _store.Load().InterfaceLanguage;
        languagePicker.SelectedIndex = previewLanguage switch { "zh-CN" => 1, "en" => 2, _ => 0 };
        languageRow.Children.Add(languagePicker);
        var applyLanguage = new Button { Content = "Apply and reopen Settings", Height = 32 };
        applyLanguage.Click += (_, _) =>
        {
            var selected = (languagePicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "system";
            _store.Save(_store.Load() with { InterfaceLanguage = selected });
            _settingsWindow?.Close();
            _settingsWindow = null;
            OpenSettings();
            _trayMenuPreview?.Dispose();
            _trayMenuPreview = null;
        };
        languageRow.Children.Add(applyLanguage);
        root.Children.Add(languageRow);

        var settings = new Button { Content = "Open Settings window", Height = 42, Margin = new Thickness(0, 0, 0, 12) };
        settings.Click += (_, _) => OpenSettings();
        root.Children.Add(settings);
        root.Children.Add(new TextBlock
        {
            Text = "Floater demonstrations (synthetic, no AI request):",
            Margin = new Thickness(0, 0, 0, 8),
            FontWeight = FontWeights.Medium,
        });
        root.Children.Add(new TextBlock
        {
            Text = "Loading uses one WebView SVG ghost with no background, border, or shadow. First-time WebView initialization may briefly appear blank. No changes follows the configured opacity; successful Copy briefly shows a green check.",
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 103, 113)),
        });
        root.Children.Add(StateButton("Loading (sustained)", ShowLoading));
        root.Children.Add(StateButton("Quick response transition", ShowQuickResponse));
        root.Children.Add(StateButton("No changes", ShowUnchanged));
        root.Children.Add(StateButton("Corrected text and diff", ShowEdited));
        root.Children.Add(StateButton("Long multi-line diff", ShowLongEdited));
        root.Children.Add(StateButton("Word boundaries and long token", ShowWordBoundaryEdited));
        root.Children.Add(StateButton("Failure", ShowError));
        if (_resultFixturePath is not null && File.Exists(_resultFixturePath))
        {
            root.Children.Add(new TextBlock
            {
                Text = "Verified local Codex CLI result · gpt-6-luna · synthetic text · no request sent by preview",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 6),
                Foreground = new SolidColorBrush(Color.FromRgb(75, 86, 110)),
            });
            root.Children.Add(StateButton("Load verified gpt-6-luna correction", ShowRealCorrectionFixture));
        }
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
        else if (_openServiceSettingsForUiTest)
            Loaded += (_, _) =>
            {
                var settings = OpenSettings();
                settings.SelectPreviewPage("service");
                settings.ExpandPreviewProfileManagement();
            };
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

        _settingsWindow = new SettingsWindow(_store, _hotkey, _store.Load(), static _ => { },
            previewOnly: true, allowModelRefreshInPreview: _allowModelRefreshInPreview,
            previewWidth: _settingsWidth, previewHeight: _settingsHeight);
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
        var settings = _store.Load();
        var floater = new CorrectionFloater(settings.FloaterOpacity, settings.InterfaceLanguage);
        floater.InputDiagnostic += AppendInputDiagnostic;
        _floater = floater;
        floater.Closed += (_, _) =>
        {
            if (ReferenceEquals(_floater, floater)) _floater = null;
        };
        return floater;
    }

    private void AppendInputDiagnostic(string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _inputDiagnosticLines.Add($"{DateTime.Now:HH:mm:ss.fff} {message}");
            if (_inputDiagnosticLines.Count > 48)
                _inputDiagnosticLines.RemoveAt(0);
            _inputDiagnostics.Text = "Read-only GetForegroundWindow / input trace" + Environment.NewLine + string.Join(Environment.NewLine, _inputDiagnosticLines);
            _inputDiagnosticsScroll.ScrollToEnd();
        });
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
                dark: false,
                interfaceLanguage: _store.Load().InterfaceLanguage);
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

    private void ShowWordBoundaryEdited()
    {
        var longToken = "https://example.test/" + new string('x', 180);
        var original = $"A narrow line wraps ordinary English words at spaces.\nThe correciton must keep this entire word together across colored diff spans.\nLong token: {longToken}";
        var corrected = $"A narrow line wraps ordinary English words at spaces.\nThe correction must keep this entire word together across colored diff spans.\nLong token: {longToken}";
        var floater = NewFloater();
        floater.ShowEdited(corrected, TextDiff.Create(original, corrected));
    }

    private void ShowError()
    {
        var floater = NewFloater();
        floater.ShowError("Synthetic preview error. No request was sent.");
    }

    private void ShowRealCorrectionFixture()
    {
        if (_resultFixturePath is null || !File.Exists(_resultFixturePath)) return;
        try
        {
            var fixture = JsonSerializer.Deserialize<RealCorrectionFixture>(
                File.ReadAllText(_resultFixturePath),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (fixture is null
                || !string.Equals(fixture.Model, "gpt-6-luna", StringComparison.Ordinal)
                || !fixture.Source.StartsWith("GhostEdit.Core EasyDictProviderFactory + CorrectionWorkflow; local Codex CLI; real model response", StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(fixture.SyntheticInput)
                || string.IsNullOrWhiteSpace(fixture.CorrectedOutput))
                return;

            var floater = NewFloater();
            floater.ShowEdited(fixture.CorrectedOutput, TextDiff.Create(fixture.SyntheticInput, fixture.CorrectedOutput));
        }
        catch (IOException)
        {
            ShowError();
        }
        catch (JsonException)
        {
            ShowError();
        }
    }

    private sealed record RealCorrectionFixture(
        string Source,
        string Model,
        string TargetLanguage,
        string SyntheticInput,
        string CorrectedOutput,
        bool Unchanged,
        DateTimeOffset CreatedUtc);
}
