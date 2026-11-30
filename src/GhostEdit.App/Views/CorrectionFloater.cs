using GhostEdit.Core.Text;
using GhostEdit.App.Platform;
using GhostEdit.App.Localization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GhostEdit.App.Views;

public sealed class CorrectionFloater : Window
{
    private const int WmMouseActivate = 0x0021;
    private const int WmNcHitTest = 0x0084;
    private const int MaNoActivate = 3;
    private const int WhMouseLl = 14;
    private const int GwlExStyle = -20;
    private const int WsExNoActivate = 0x08000000;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmXButtonDown = 0x020B;
    private const int WmXButtonUp = 0x020C;
    private const uint GaRoot = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const int SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly NonActivatingWebView2CompositionControl _webView;
    private readonly Border _copyButton;
    private readonly Border _replaceButton;
    private readonly Border _scrollTrack;
    private readonly Border _scrollThumb;
    private readonly TextBlock _fallbackText;
    private readonly LowLevelMouseProc _mouseProc;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _closeTimer;
    private readonly DispatcherTimer _postCloseDiagnosticTimer;
    private Action? _onCancel;
    private string? _correctedText;
    private SelectedText? _selection;
    private IntPtr _selectionWindow;
    private readonly double _backgroundOpacity;
    private readonly string _interfaceLanguage;
    private IntPtr _mouseHook;
    private bool _isLoading;
    private bool _dismissed;
    private bool _hasReportedNcHitTest;
    private bool _initialNavigationRequested;
    private bool _documentReady;
    private bool _closedForDiagnostics;
    private double _scrollClientHeight;
    private double _scrollHeight;
    private double _scrollTop;
    private double _scrollDragOffset;

    public event Action<string>? InputDiagnostic;

    public CorrectionFloater(double backgroundOpacity = 0.86, string interfaceLanguage = AppText.SystemLanguage)
    {
        _backgroundOpacity = double.IsFinite(backgroundOpacity) ? Math.Clamp(backgroundOpacity, 0, 1.0) : 0.86;
        _interfaceLanguage = interfaceLanguage;
        Title = "GhostEdit Correction";
        System.Windows.Automation.AutomationProperties.SetName(this, "GhostEdit Correction");
        Width = 40;
        Height = 40;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;

        _webView = new NonActivatingWebView2CompositionControl
        {
            DefaultBackgroundColor = System.Drawing.Color.Transparent,
        };
        _webView.PreviewMouseWheel += (_, args) =>
        {
            if (_currentState.Mode == "edited")
                ReportInputDiagnostic($"composition control received WPF wheel delta={args.Delta}");
        };
        _fallbackText = new TextBlock
        {
            Text = AppText.Get("GhostEdit could not load this floater.", _interfaceLanguage),
            Foreground = System.Windows.Media.Brushes.DarkRed,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)Math.Round(_backgroundOpacity * 255), 250, 248, 242)),
            Padding = new Thickness(12),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _copyButton = new Border
        {
            Width = 24,
            Height = 24,
            Margin = new Thickness(0, 0, 36, 0),
            CornerRadius = new CornerRadius(5),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Background = System.Windows.Media.Brushes.Transparent,
            Focusable = false,
            Visibility = Visibility.Collapsed,
            ToolTip = AppText.Get("Copy corrected text", _interfaceLanguage),
            Child = CreateCopyIcon(),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        System.Windows.Automation.AutomationProperties.SetName(_copyButton, AppText.Get("Copy corrected text", _interfaceLanguage));
        System.Windows.Automation.AutomationProperties.SetAutomationId(_copyButton, "CopyCorrectedTextButton");
        _copyButton.MouseLeftButtonDown += (_, args) =>
        {
            args.Handled = true;
            _copyButton.CaptureMouse();
            _copyButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(31, 0, 0, 0));
        };
        _copyButton.MouseLeftButtonUp += (_, args) =>
        {
            args.Handled = true;
            _copyButton.ReleaseMouseCapture();
            _copyButton.Background = System.Windows.Media.Brushes.Transparent;
            if (_copyButton.IsMouseOver) CopyCorrectedText();
        };
        _copyButton.MouseEnter += (_, _) => _copyButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(18, 0, 0, 0));
        _copyButton.MouseLeave += (_, _) => _copyButton.Background = System.Windows.Media.Brushes.Transparent;

        _replaceButton = new Border
        {
            Width = 24,
            Height = 24,
            Margin = new Thickness(0, 0, 8, 0),
            CornerRadius = new CornerRadius(5),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Background = System.Windows.Media.Brushes.Transparent,
            Focusable = false,
            Visibility = Visibility.Collapsed,
            ToolTip = AppText.Get("Copy and replace selected text", _interfaceLanguage),
            Child = CreateReplaceIcon(),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        System.Windows.Automation.AutomationProperties.SetName(_replaceButton, AppText.Get("Copy and replace selected text", _interfaceLanguage));
        System.Windows.Automation.AutomationProperties.SetAutomationId(_replaceButton, "CopyAndReplaceSelectedTextButton");
        _replaceButton.MouseLeftButtonDown += (_, args) =>
        {
            args.Handled = true;
            _replaceButton.CaptureMouse();
            _replaceButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(31, 0, 0, 0));
        };
        _replaceButton.MouseLeftButtonUp += (_, args) =>
        {
            args.Handled = true;
            _replaceButton.ReleaseMouseCapture();
            _replaceButton.Background = System.Windows.Media.Brushes.Transparent;
            if (_replaceButton.IsMouseOver) CopyAndReplaceSelection();
        };
        _replaceButton.MouseEnter += (_, _) => _replaceButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(18, 0, 0, 0));
        _replaceButton.MouseLeave += (_, _) => _replaceButton.Background = System.Windows.Media.Brushes.Transparent;

        _scrollThumb = new Border
        {
            Width = 6,
            Height = 28,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(145, 90, 94, 104)),
            CornerRadius = new CornerRadius(3),
        };
        var scrollCanvas = new Canvas();
        scrollCanvas.Children.Add(_scrollThumb);
        _scrollTrack = new Border
        {
            Width = 16,
            Margin = new Thickness(0, 6, 60, 6),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = System.Windows.Media.Brushes.Transparent,
            Visibility = Visibility.Collapsed,
            Child = scrollCanvas,
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        System.Windows.Automation.AutomationProperties.SetName(_scrollTrack, "Diff scrollbar");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_scrollTrack, "DiffScrollTrack");
        _scrollTrack.SizeChanged += (_, _) => UpdateScrollThumb();
        _scrollTrack.MouseLeftButtonDown += OnScrollTrackMouseDown;
        _scrollTrack.MouseMove += OnScrollTrackMouseMove;
        _scrollTrack.MouseLeftButtonUp += OnScrollTrackMouseUp;
        _scrollTrack.LostMouseCapture += (_, _) => _scrollTrack.Background = System.Windows.Media.Brushes.Transparent;
        _scrollTrack.MouseEnter += (_, _) => _scrollTrack.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(9, 0, 0, 0));
        _scrollTrack.MouseLeave += (_, _) =>
        {
            if (!_scrollTrack.IsMouseCaptured) _scrollTrack.Background = System.Windows.Media.Brushes.Transparent;
        };

        var content = new Grid();
        content.Children.Add(_webView);
        content.Children.Add(_fallbackText);
        content.Children.Add(_scrollTrack);
        content.Children.Add(_replaceButton);
        content.Children.Add(_copyButton);
        Content = content;
        _webView.Loaded += InitializeWebView;
        SourceInitialized += OnSourceInitialized;
        Closed += OnClosed;

        _mouseProc = MouseHookProc;
        _timer = new DispatcherTimer(DispatcherPriority.Background);
        _timer.Tick += (_, _) => Dismiss(userInitiated: false, reason: "auto-dismiss");
        _closeTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(140) };
        _closeTimer.Tick += (_, _) =>
        {
            _closeTimer.Stop();
            Close();
        };
        _postCloseDiagnosticTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
        _postCloseDiagnosticTimer.Tick += (_, _) =>
        {
            _postCloseDiagnosticTimer.Stop();
            ReportInputDiagnostic($"floater dismissed state=closed foregroundAfterClose=0x{GetForegroundWindow().ToInt64():X}");
            UnhookMouseMonitor();
        };
    }

    public void ShowLoading(SelectedText? selection, Action onCancel, IntPtr selectionWindow = default)
    {
        _selection = selection;
        _selectionWindow = selectionWindow;
        _isLoading = true;
        _onCancel = onCancel;
        _correctedText = null;
        SetFloaterSize(38, 38);
        SetPlacement(selection);
        ShowWithoutActivationWithDiagnostic("loading");
        SetState(new FloaterState("loading", "", Array.Empty<DiffSegment>()));
        StartOutsideClickMonitor();
    }

    public void ShowUnchanged()
    {
        _isLoading = false;
        _correctedText = null;
        SetFloaterSize(40, 26);
        EnsureVisible();
        SetState(new FloaterState("unchanged", "", Array.Empty<DiffSegment>()));
    }

    public void ShowEdited(string correctedText, IReadOnlyList<DiffSegment> diff)
    {
        _isLoading = false;
        _correctedText = correctedText;
        SetEditedSize(diff);
        EnsureVisible();
        _timer.Stop();
        SetState(new FloaterState("edited", "", diff));
    }

    public void ShowError(string message)
    {
        _isLoading = false;
        _correctedText = null;
        var formatted = Measure(message, 141, 13, FontWeights.Medium);
        SetFloaterSize(180, Math.Clamp(Math.Ceiling(formatted.Height * 1.15 + 12), 36, 72));
        EnsureVisible();
        SetState(new FloaterState("failed", message, Array.Empty<DiffSegment>()));
        StartAutoDismiss(TimeSpan.FromSeconds(2.5));
    }

    private async void InitializeWebView(object sender, RoutedEventArgs e)
    {
        try
        {
            await _webView.EnsureCoreWebView2Async();
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _webView.CoreWebView2.WebMessageReceived += OnWebMessage;
            _webView.CoreWebView2.DOMContentLoaded += OnDocumentReady;
            NavigateCurrent();
        }
        catch
        {
            _isLoading = false;
            _fallbackText.Visibility = Visibility.Visible;
            StartAutoDismiss(TimeSpan.FromSeconds(2.5));
        }
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        var message = args.TryGetWebMessageAsString();
        if (message.StartsWith("diag:", StringComparison.Ordinal))
        {
            ReportInputDiagnostic(message[5..]);
            return;
        }
        if (message.StartsWith("scroll:", StringComparison.Ordinal))
        {
            UpdateScrollMetrics(message[7..]);
            return;
        }
        if (message == "unchanged-painted" && _currentState.Mode == "unchanged")
        {
            StartAutoDismiss(TimeSpan.FromSeconds(1.2));
            return;
        }
    }

    private void UpdateScrollMetrics(string metrics)
    {
        var values = metrics.Split('|');
        if (values.Length != 3 ||
            !double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out _scrollClientHeight) ||
            !double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _scrollHeight) ||
            !double.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out _scrollTop))
            return;

        _scrollTrack.Visibility = _currentState.Mode == "edited" && _scrollHeight > _scrollClientHeight + 1
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateScrollThumb();
        if (InputDiagnostic is not null)
            ReportInputDiagnostic($"scroll metrics clientHeight={_scrollClientHeight:0} scrollHeight={_scrollHeight:0} scrollTop={_scrollTop:0}");
    }

    private void UpdateScrollThumb()
    {
        if (_scrollTrack.Child is not Canvas || _scrollHeight <= 0) return;
        var trackHeight = Math.Max(0, _scrollTrack.ActualHeight);
        if (trackHeight <= 0) return;
        var thumbHeight = Math.Clamp(trackHeight * _scrollClientHeight / _scrollHeight, Math.Min(26, trackHeight), trackHeight);
        _scrollThumb.Height = thumbHeight;
        var scrollRange = Math.Max(0, _scrollHeight - _scrollClientHeight);
        var thumbRange = Math.Max(0, trackHeight - thumbHeight);
        var thumbTop = scrollRange == 0 ? 0 : thumbRange * Math.Clamp(_scrollTop / scrollRange, 0, 1);
        Canvas.SetLeft(_scrollThumb, (16 - _scrollThumb.Width) / 2);
        Canvas.SetTop(_scrollThumb, thumbTop);
    }

    private void OnScrollTrackMouseDown(object sender, MouseButtonEventArgs args)
    {
        args.Handled = true;
        if (_scrollHeight <= _scrollClientHeight || _scrollClientHeight <= 0) return;
        _scrollTrack.CaptureMouse();
        var pointerY = args.GetPosition(_scrollTrack).Y;
        var currentTop = Canvas.GetTop(_scrollThumb);
        var currentBottom = currentTop + _scrollThumb.ActualHeight;
        _scrollDragOffset = pointerY >= currentTop && pointerY <= currentBottom
            ? pointerY - currentTop
            : _scrollThumb.ActualHeight / 2;
        SetScrollFromTrack(pointerY);
    }

    private void OnScrollTrackMouseMove(object sender, System.Windows.Input.MouseEventArgs args)
    {
        if (!_scrollTrack.IsMouseCaptured) return;
        args.Handled = true;
        SetScrollFromTrack(args.GetPosition(_scrollTrack).Y);
    }

    private void OnScrollTrackMouseUp(object sender, MouseButtonEventArgs args)
    {
        if (!_scrollTrack.IsMouseCaptured) return;
        args.Handled = true;
        _scrollTrack.ReleaseMouseCapture();
    }

    private void SetScrollFromTrack(double pointerY)
    {
        var trackHeight = Math.Max(0, _scrollTrack.ActualHeight);
        var thumbHeight = _scrollThumb.ActualHeight;
        var thumbRange = Math.Max(0, trackHeight - thumbHeight);
        var scrollRange = Math.Max(0, _scrollHeight - _scrollClientHeight);
        if (thumbRange <= 0 || scrollRange <= 0 || _webView.CoreWebView2 is null) return;
        var thumbTop = Math.Clamp(pointerY - _scrollDragOffset, 0, thumbRange);
        var scrollTop = thumbTop / thumbRange * scrollRange;
        _ = _webView.CoreWebView2.ExecuteScriptAsync($"window.ghostEditScrollTo && window.ghostEditScrollTo({scrollTop.ToString(CultureInfo.InvariantCulture)});");
    }

    private void CopyCorrectedText() => CopyText(replaceSelection: false);

    private void CopyAndReplaceSelection() => CopyText(replaceSelection: true);

    private void CopyText(bool replaceSelection)
    {
        if (_correctedText is null) return;
        try
        {
            var foregroundBefore = GetForegroundWindow();
            System.Windows.Clipboard.SetText(_correctedText, System.Windows.TextDataFormat.UnicodeText);
            if (replaceSelection)
            {
                var pasteOutcome = TryPasteIntoOriginalSelection();
                if (pasteOutcome != PasteOutcome.Pasted)
                {
                    // A failed paste is not always a lost selection: the send itself can be rejected
                    // (for example UIPI blocking input into a higher-integrity window). Report the two
                    // cases separately so a copied-but-unpasted result is not described as a lost selection.
                    _replaceButton.ToolTip = AppText.Get(pasteOutcome == PasteOutcome.InputRejected
                        ? "Copied, but GhostEdit could not paste it automatically. Paste it yourself."
                        : "Copied, but the original selection is no longer available.", _interfaceLanguage);
                    ReportInputDiagnostic($"replace copiedOnly reason={pasteOutcome} foreground=0x{foregroundBefore.ToInt64():X} target=0x{_selectionWindow.ToInt64():X}");
                    return;
                }

                ReportInputDiagnostic($"replace handled foregroundBefore=0x{foregroundBefore.ToInt64():X} foregroundAfter=0x{GetForegroundWindow().ToInt64():X}");
                Dismiss(userInitiated: false, reason: "replace-completed");
                return;
            }
            var feedbackButton = replaceSelection ? _replaceButton : _copyButton;
            feedbackButton.ToolTip = AppText.Get(replaceSelection ? "Replaced" : "Copied", _interfaceLanguage);
            feedbackButton.Child = CreateCheckIcon();
            _ = ResetButtonFeedbackAsync(feedbackButton, replaceSelection);
            ReportInputDiagnostic($"{(replaceSelection ? "replace" : "copy")} handled foregroundBefore=0x{foregroundBefore.ToInt64():X} foregroundAfter=0x{GetForegroundWindow().ToInt64():X}");
        }
        catch
        {
            ShowError(AppText.Get("Could not copy. Try again.", _interfaceLanguage));
        }
    }

    private enum PasteOutcome
    {
        Pasted,
        SelectionUnavailable,
        InputRejected,
    }

    private PasteOutcome TryPasteIntoOriginalSelection()
    {
        var foreground = GetForegroundWindow();
        var foregroundRoot = foreground == IntPtr.Zero ? IntPtr.Zero : GetAncestor(foreground, GaRoot);
        if (_selectionWindow == IntPtr.Zero || foregroundRoot != _selectionWindow || _selection is null)
            return PasteOutcome.SelectionUnavailable;

        var currentSelection = SelectionReader.ReadFocusedSelection();
        if (currentSelection.Status != SelectionReadStatus.Success ||
            !string.Equals(currentSelection.Selection?.Text, _selection.Text, StringComparison.Ordinal))
            return PasteOutcome.SelectionUnavailable;

        var inputs = new[]
        {
            KeyInput(VkControl, keyUp: false), KeyInput(VkV, keyUp: false),
            KeyInput(VkV, keyUp: true), KeyInput(VkControl, keyUp: true),
        };
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
        if (sent == (uint)inputs.Length) return PasteOutcome.Pasted;

        // A partial send must not leave a modifier held in the target application.
        SendInput(2,
        [
            KeyInput(VkV, keyUp: true),
            KeyInput(VkControl, keyUp: true),
        ], Marshal.SizeOf<NativeInput>());
        return PasteOutcome.InputRejected;
    }

    private static NativeInput KeyInput(ushort key, bool keyUp) => new()
    {
        Type = InputKeyboard,
        Union = new NativeInputUnion
        {
            Keyboard = new NativeKeyboardInput { VirtualKey = key, Flags = keyUp ? KeyEventKeyUp : 0 },
        },
    };

    private void SetState(FloaterState state)
    {
        _currentState = state;
        _copyButton.Visibility = state.Mode == "edited" ? Visibility.Visible : Visibility.Collapsed;
        _replaceButton.Visibility = state.Mode == "edited" ? Visibility.Visible : Visibility.Collapsed;
        if (state.Mode != "edited") _scrollTrack.Visibility = Visibility.Collapsed;
        if (state.Mode != "edited")
        {
            _copyButton.ToolTip = AppText.Get("Copy corrected text", _interfaceLanguage);
            _copyButton.Child = CreateCopyIcon();
            _replaceButton.ToolTip = AppText.Get("Copy and replace selected text", _interfaceLanguage);
            _replaceButton.Child = CreateReplaceIcon();
        }
        NavigateCurrent();
    }

    private async Task ResetButtonFeedbackAsync(Border button, bool replaceSelection)
    {
        await Task.Delay(1100);
        if (!IsLoaded || _currentState.Mode != "edited") return;
        button.ToolTip = AppText.Get(replaceSelection ? "Copy and replace selected text" : "Copy corrected text", _interfaceLanguage);
        button.Child = replaceSelection ? CreateReplaceIcon() : CreateCopyIcon();
    }

    private static FrameworkElement CreateCopyIcon() => new System.Windows.Shapes.Path
    {
        Width = 18,
        Height = 18,
        Stretch = Stretch.Uniform,
        Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(98, 102, 108)),
        StrokeThickness = 1.35,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        Data = Geometry.Parse("M5.4,2.3 H12.3 A1.2,1.2 0 0 1 13.5,3.5 V11 A1.2,1.2 0 0 1 12.3,12.2 H5.4 A1.2,1.2 0 0 1 4.2,11 V3.5 A1.2,1.2 0 0 1 5.4,2.3 Z M10.5,5.1 H3.8 A1.4,1.4 0 0 0 2.4,6.5 V13.3 A1.4,1.4 0 0 0 3.8,14.7 H9.3 A1.4,1.4 0 0 0 10.7,13.3 V7.8"),
    };

    private static FrameworkElement CreateCheckIcon() => new System.Windows.Shapes.Path
    {
        Width = 18,
        Height = 18,
        Stretch = Stretch.Uniform,
        Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 128, 56)),
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        Data = Geometry.Parse("M3,8.3 L6.1,11.4 L13,4.7"),
    };

    private static FrameworkElement CreateReplaceIcon() => new TextBlock
    {
        Width = 20,
        Height = 20,
        Text = "⇄",
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol"),
        FontSize = 16,
        Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(98, 102, 108)),
        TextAlignment = System.Windows.TextAlignment.Center,
        HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private sealed class NonActivatingWebView2CompositionControl : WebView2CompositionControl
    {
        protected override void OnMouseDown(MouseButtonEventArgs e) => e.Handled = true;

        protected override void OnMouseUp(MouseButtonEventArgs e) => e.Handled = true;
    }

    private async void OnDocumentReady(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
    {
        _documentReady = true;
        await ApplyCurrentStateAsync();
    }

    private void EnsureVisible()
    {
        if (IsVisible) return;
        SetPlacement(_selection);
        ShowWithoutActivationWithDiagnostic(_currentState.Mode);
        StartOutsideClickMonitor();
    }

    private void ShowWithoutActivationWithDiagnostic(string mode)
    {
        var foregroundBefore = GetForegroundWindow();
        Show();
        var foregroundAfter = GetForegroundWindow();
        ReportInputDiagnostic($"floater shown mode={mode} hwnd=0x{new WindowInteropHelper(this).Handle.ToInt64():X} foregroundBefore=0x{foregroundBefore.ToInt64():X} foregroundAfter=0x{foregroundAfter.ToInt64():X}");
    }

    private FloaterState _currentState = new("loading", "Checking…", Array.Empty<DiffSegment>());

    private void NavigateCurrent()
    {
        if (_webView.CoreWebView2 is null) return;
        if (!_initialNavigationRequested)
        {
            var json = JsonSerializer.Serialize(GetVisibleState(), JsonOptions);
            _initialNavigationRequested = true;
            _webView.NavigateToString(Html.Replace("__STATE_JSON__", json, StringComparison.Ordinal));
            return;
        }
        if (_documentReady) _ = ApplyCurrentStateAsync();
    }

    private FloaterState GetVisibleState() => _currentState with
    {
        BackgroundOpacity = _backgroundOpacity,
        ReduceMotion = !SystemParameters.ClientAreaAnimation,
        DiagnosticsEnabled = InputDiagnostic is not null,
    };

    private async Task ApplyCurrentStateAsync()
    {
        if (_webView.CoreWebView2 is null || !_documentReady) return;
        var json = JsonSerializer.Serialize(GetVisibleState(), JsonOptions);
        try { await _webView.CoreWebView2.ExecuteScriptAsync($"window.ghostEditSetState({json});"); }
        catch (InvalidOperationException) { }
        catch (COMException) { }
    }

    private void StartAutoDismiss(TimeSpan duration)
    {
        _timer.Stop();
        _timer.Interval = duration;
        _timer.Start();
    }

    private void SetPlacement(SelectedText? selection)
    {
        var mouse = GetCursorPos(out var cursor) ? cursor : new NativePoint(800, 500);
        var x = selection?.Anchor is { } anchor ? (int)anchor.Left : mouse.X;
        var y = selection?.Anchor is { } positioned ? (int)positioned.Bottom : mouse.Y;
        var monitor = MonitorFromPoint(new NativePoint(x, y), 2);
        var scale = GetMonitorScale(monitor);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            info.Work = new NativeRect(0, 0, 1920, 1080);
        }

        var work = info.Work;
        const int margin = 12;
        var widthPx = (int)(Width * scale);
        var heightPx = (int)(Height * scale);
        var leftPx = Math.Clamp(x, work.Left + margin, Math.Max(work.Left + margin, work.Right - widthPx - margin));
        var topPx = y + heightPx + margin <= work.Bottom - margin
            ? y + margin
            : Math.Max(work.Top + margin, y - heightPx - margin);
        Left = leftPx / scale;
        Top = topPx / scale;
    }

    private void SetFloaterSize(double width, double height)
    {
        Width = width;
        Height = height;
        SetPlacement(_selection);
    }

    private void SetEditedSize(IReadOnlyList<DiffSegment> diff)
    {
        var mouse = GetCursorPos(out var cursor) ? cursor : new NativePoint(800, 500);
        var point = _selection?.Anchor is { } anchor ? new NativePoint((int)anchor.Left, (int)anchor.Bottom) : mouse;
        var monitor = MonitorFromPoint(point, 2);
        var scale = GetMonitorScale(monitor);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) info.Work = new NativeRect(0, 0, 1920, 1080);
        var maxWidth = Math.Max(180, Math.Min(600, (info.Work.Right - info.Work.Left) / scale - 32));
        var maxHeight = Math.Max(80, (info.Work.Bottom - info.Work.Top) / scale - 32);
        const double reservedWidth = 110;
        var maxTextWidth = Math.Max(48, maxWidth - reservedWidth);
        var text = string.Concat(diff.Select(segment => segment.Text));
        var formatted = Measure(text, maxTextWidth, 16, FontWeights.Normal);
        formatted.LineHeight = 16 * 1.45;
        var textWidth = Math.Min(maxTextWidth, Math.Max(24, Math.Ceiling(formatted.WidthIncludingTrailingWhitespace)));
        var textHeight = Math.Max(21, Math.Ceiling(formatted.Height + 2));
        var desiredWidth = textWidth + reservedWidth;
        var desiredHeight = Math.Max(36, textHeight + 12);
        SetFloaterSize(Math.Min(maxWidth, desiredWidth), Math.Min(maxHeight, desiredHeight));
    }

    private FormattedText Measure(string text, double maxWidth, double fontSize, FontWeight weight)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            System.Windows.FlowDirection.LeftToRight,
            new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            fontSize,
            System.Windows.Media.Brushes.Black,
            Math.Max(1, VisualTreeHelper.GetDpi(this).PixelsPerDip));
        formatted.MaxTextWidth = Math.Max(1, maxWidth);
        return formatted;
    }

    private static double GetMonitorScale(IntPtr monitor)
    {
        try
        {
            if (GetDpiForMonitor(monitor, 0, out var dpiX, out _) == 0 && dpiX > 0)
                return Math.Max(1, dpiX / 96.0);
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return Math.Max(1, GetDpiForSystem() / 96.0);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var extendedStyle = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        var noActivateStyle = extendedStyle | WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(noActivateStyle));
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | (uint)SwpNoActivate | SwpFrameChanged);
        ReportInputDiagnostic($"native WS_EX_NOACTIVATE enabled={(GetWindowLongPtr(hwnd, GwlExStyle).ToInt64() & WsExNoActivate) != 0} hwnd=0x{hwnd.ToInt64():X}");
        var source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(WindowProc);
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmNcHitTest && !_hasReportedNcHitTest)
        {
            _hasReportedNcHitTest = true;
            ReportInputDiagnostic("WM_NCHITTEST reached floating host");
        }
        if (message == WmMouseActivate)
        {
            handled = true;
            return new IntPtr(MaNoActivate);
        }
        return IntPtr.Zero;
    }

    private void StartOutsideClickMonitor()
    {
        if (_mouseHook != IntPtr.Zero) return;
        _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseProc, GetModuleHandle(null), 0);
    }

    private IntPtr MouseHookProc(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var hookData = Marshal.PtrToStructure<MouseHookData>(data);
            if (_closedForDiagnostics)
            {
                if (InputDiagnostic is not null && IsButtonUp(message))
                {
                    var point = hookData.Point;
                    var target = WindowFromPoint(point);
                    var root = target == IntPtr.Zero ? IntPtr.Zero : GetAncestor(target, GaRoot);
                    ReportInputDiagnostic($"mouse-up after close point=({point.X},{point.Y}) target=0x{target.ToInt64():X} root=0x{root.ToInt64():X} foreground=0x{GetForegroundWindow().ToInt64():X}");
                }
                return CallNextHookEx(_mouseHook, code, message, data);
            }
            if (IsButtonDown(message) || IsButtonUp(message))
            {
                var point = hookData.Point;
                var floaterHandle = new WindowInteropHelper(this).Handle;
                if (!GetWindowRect(floaterHandle, out var rect) ||
                    point.X < rect.Left || point.X >= rect.Right || point.Y < rect.Top || point.Y >= rect.Bottom)
                {
                    var target = WindowFromPoint(point);
                    var root = target == IntPtr.Zero ? IntPtr.Zero : GetAncestor(target, GaRoot);
                    ReportInputDiagnostic($"outside {MouseAction(message)} point=({point.X},{point.Y}) target=0x{target.ToInt64():X} root=0x{root.ToInt64():X} foreground=0x{GetForegroundWindow().ToInt64():X}");
                    if (IsButtonDown(message))
                    {
                        Dispatcher.BeginInvoke(() => Dismiss(userInitiated: true, reason: "outside-click"));
                    }
                }
                else
                {
                    var target = WindowFromPoint(point);
                    var root = target == IntPtr.Zero ? IntPtr.Zero : GetAncestor(target, GaRoot);
                    ReportInputDiagnostic($"{MouseAction(message)} point=({point.X},{point.Y}) target=0x{target.ToInt64():X} root=0x{root.ToInt64():X} floater=0x{floaterHandle.ToInt64():X} foreground=0x{GetForegroundWindow().ToInt64():X}");
                }
            }
        }
        return CallNextHookEx(_mouseHook, code, message, data);
    }

    private void ReportInputDiagnostic(string message) => InputDiagnostic?.Invoke(message);

    private static bool IsButtonDown(IntPtr message) => message.ToInt32() is
        WmLButtonDown or WmRButtonDown or WmMButtonDown or WmXButtonDown;

    private static bool IsButtonUp(IntPtr message) => message.ToInt32() is
        WmLButtonUp or WmRButtonUp or WmMButtonUp or WmXButtonUp;

    private static string MouseAction(IntPtr message) => message.ToInt32() switch
    {
        WmLButtonDown or WmRButtonDown or WmMButtonDown or WmXButtonDown => "mouse-down",
        WmLButtonUp or WmRButtonUp or WmMButtonUp or WmXButtonUp => "mouse-up",
        _ => $"mouse-0x{message.ToInt32():X}",
    };

    private void Dismiss(bool userInitiated, string reason)
    {
        if (_dismissed) return;
        _dismissed = true;
        ReportInputDiagnostic($"floater dismissed reason={reason} foregroundBeforeClose=0x{GetForegroundWindow().ToInt64():X}");
        _timer.Stop();
        if (userInitiated && _isLoading) _onCancel?.Invoke();
        _isLoading = false;
        IsHitTestVisible = false;
        if (SystemParameters.ClientAreaAnimation && _webView.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.ExecuteScriptAsync("window.ghostEditDismiss && window.ghostEditDismiss()");
            _closeTimer.Start();
        }
        else Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _closedForDiagnostics = true;
        var foregroundBeforeClose = GetForegroundWindow();
        ReportInputDiagnostic($"floater dismissed state=closed foregroundBeforeClose=0x{foregroundBeforeClose.ToInt64():X}");
        _timer.Stop();
        _closeTimer.Stop();
        if (InputDiagnostic is not null && _mouseHook != IntPtr.Zero)
            _postCloseDiagnosticTimer.Start();
        else
            UnhookMouseMonitor();
        _webView.Dispose();
    }

    private void UnhookMouseMonitor()
    {
        if (_mouseHook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_mouseHook);
        _mouseHook = IntPtr.Zero;
    }

    private sealed record FloaterState(string Mode, string Message, IReadOnlyList<DiffSegment> Diff, double BackgroundOpacity = 0.86, bool ReduceMotion = false,
        bool DiagnosticsEnabled = false);

    private const string Html = """
        <!doctype html><html><head><meta charset="utf-8"><style>
        html,body{margin:0;width:100%;height:100%;background:transparent;font:15px 'Segoe UI',sans-serif;color:#171717;overflow:hidden}
        :root{--ghost-neutral:#383b44;--ghost-cutout:#faf8f2}body{display:grid;grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(0,1fr);place-items:center}.card{box-sizing:border-box;width:100%;min-width:0;max-width:100%;height:100%;min-height:28px;max-height:100%;padding:5px 8px;border-radius:6px;border:1px solid rgba(255,255,255,.35);background:rgba(250,248,242,var(--card-alpha,.10));box-shadow:0 3px 12px rgba(0,0,0,.18);display:flex;align-items:center;gap:6px;opacity:1;transform:translateY(0) scale(1);animation:arrive .22s cubic-bezier(.2,.8,.2,1) both}
        .ghost{width:18px;height:18px;flex:none}.ghost svg{display:block;width:100%;height:100%}.message{font-size:14px;line-height:1.45}.diff{box-sizing:border-box;width:0;height:100%;align-self:stretch;flex:1 1 0;min-width:0;max-width:100%;min-height:0;max-height:100%;padding-right:16px;overflow-x:auto;overflow-y:auto;scrollbar-width:none;line-height:1.45;font-size:16px;white-space:pre-wrap;overflow-wrap:normal;word-break:normal;hyphens:none;user-select:none}.diff::-webkit-scrollbar{display:none;width:0;height:0}.equal{color:#202124}.deletion{color:#c62828;text-decoration:line-through}.insertion{color:#188038}
        .card.loading{padding:3px;background:transparent!important;border-color:transparent!important;box-shadow:none!important}.card.loading .ghost{width:20px;height:20px;animation:bob .7s ease-in-out infinite alternate}@keyframes bob{to{transform:translateY(-5px)}}.card.unchanged{padding:3px 4px;gap:2px}.card.failed{padding:5px 7px 5px 8px;gap:6px}.card.failed .ghost{width:16px;height:16px}.card.failed .message{color:#c62828;font-size:13px;font-weight:500;max-width:210px;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3;overflow:hidden}#message:empty,#diff:empty,#check[hidden]{display:none}.card.unchanged .check{display:block}.check{width:13px;height:13px;color:#188038;flex:none}.card.edited{border-radius:7px}.card.unchanged,.card.failed{box-shadow:0 3px 12px rgba(0,0,0,.12)}
        @keyframes arrive{from{opacity:0;transform:translateY(4px) scale(.96)}to{opacity:1;transform:none}}.card.leaving{opacity:0;transform:translateY(-3px) scale(.98);transition:opacity .14s cubic-bezier(.2,.8,.2,1),transform .14s cubic-bezier(.2,.8,.2,1)}body.reduce-motion *,body.reduce-motion *::before,body.reduce-motion *::after{animation:none!important;transition:none!important}
        @media(prefers-color-scheme:dark){:root{--ghost-neutral:#f0f1f5;--ghost-cutout:#24262d}body{color:#f3f4f8}.card{background:rgba(37,38,43,var(--card-alpha,.10));border-color:rgba(255,255,255,.16)}.equal{color:#f1f2f5}.message{color:#f1f2f5}}
        body{font-family:"Segoe UI Variable Text","Segoe UI","Microsoft YaHei UI",sans-serif}
        .card{min-height:0;border-radius:7px;border-color:rgba(255,255,255,.62);box-shadow:inset 0 1px 0 rgba(255,255,255,.72)}
        .card.loading{justify-content:center}
        .card.unchanged{justify-content:center}
        .card.edited .ghost svg>path:first-child,.card.edited .ghost svg>circle{fill:#188038}
        .diff{padding-right:68px;overflow-x:hidden;overflow-wrap:anywhere}
        .card.failed .message{min-width:0;overflow-wrap:anywhere}
        @media(prefers-color-scheme:dark){
          .card{border-color:rgba(255,255,255,.16);box-shadow:inset 0 1px 0 rgba(255,255,255,.12)}
          .insertion,.check{color:#8bd49c}
          .deletion,.card.failed .message{color:#ff9696}
        }
        </style></head><body><main id="card" class="card"><span id="ghost" class="ghost"></span><svg id="check" class="check" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" hidden><path d="m3 8.3 3.1 3.1L13 4.7"/></svg><div id="message" class="message"></div><div id="diff" class="diff"></div></main>
        <script>
        let state=__STATE_JSON__;const card=document.getElementById('card');const message=document.getElementById('message');const diff=document.getElementById('diff');const check=document.getElementById('check');
        const ghost=(mode)=>{const fill=mode==='edited'?'#5677e8':mode==='failed'?'#d94b4b':'var(--ghost-neutral)';const hole='var(--ghost-cutout)';const glasses=mode==='loading'?'<g fill="none" stroke="'+hole+'" stroke-width="5"><circle cx="34" cy="40" r="12.5"/><circle cx="66" cy="40" r="12.5"/><path d="M46.5 40h7"/></g>':'';const mouth=mode==='failed'?'<path d="M40 66 C46 54 54 54 60 66"/>':mode==='loading'?'<ellipse cx="50" cy="60.5" rx="4.5" ry="3.5" fill="'+hole+'" stroke="none"/>':'<path d="M40 56 C46 70 54 70 60 56"/>';const pencil=mode==='edited'?'<g fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="M93 68 L74 90" stroke="#202124" stroke-width="9"/><path d="M93 68 L99 66" stroke="#f1a33c" stroke-width="7.5"/></g>':'';const eye=mode==='failed'?12:9;const eyeHeight=mode==='failed'?16:14;const drawingSize=mode==='loading'?20:mode==='failed'?14:16;const shineRadius=Math.max(0.8,(drawingSize*(mode==='failed'?0.12:0.09)*0.32))*100/drawingSize/2;const shineY=40-eyeHeight*0.12-shineRadius;const shineLeftX=34-eye*0.05+shineRadius;const shineRightX=66-eye*0.05+shineRadius;return `<svg viewBox="0 0 100 100" aria-hidden="true"><path d="M50 6 C78 6 90 18 90 40 L90 70 C90 86 84 94 74 94 C66 94 64 76 62 76 C58 76 56 94 50 94 C44 94 42 76 38 76 C34 76 32 94 26 94 C16 94 10 86 10 70 L10 40 C10 18 22 6 50 6Z" fill="${fill}"/><ellipse cx="34" cy="40" rx="${eye}" ry="${eyeHeight}" fill="${hole}"/><ellipse cx="66" cy="40" rx="${eye}" ry="${eyeHeight}" fill="${hole}"/><circle cx="${shineLeftX}" cy="${shineY}" r="${shineRadius}" fill="${fill}"/><circle cx="${shineRightX}" cy="${shineY}" r="${shineRadius}" fill="${fill}"/>${glasses}<g fill="none" stroke="${hole}" stroke-width="7" stroke-linecap="round">${mouth}</g>${pencil}</svg>`};
        const reportScrollMetrics=()=>{chrome.webview.postMessage(`scroll:${diff.clientHeight}|${diff.scrollHeight}|${diff.scrollTop}`);if(!state.diagnosticsEnabled)return;const style=getComputedStyle(diff);const r=diff.getBoundingClientRect();chrome.webview.postMessage(`diag:scroll clientHeight=${diff.clientHeight} scrollHeight=${diff.scrollHeight} scrollTop=${diff.scrollTop} overflowY=${style.overflowY} rectHeight=${Math.round(r.height)}`)};diff.addEventListener('scroll',reportScrollMetrics,{passive:true});
        window.ghostEditSetState=(next)=>{
          state=next;
          document.body.className=next.reduceMotion?'reduce-motion':'';
          card.className='card '+next.mode;
          card.style.setProperty('--card-alpha',String(next.backgroundOpacity));
          document.getElementById('ghost').innerHTML=ghost(next.mode);
          message.textContent=next.message||'';
          check.toggleAttribute('hidden',next.mode!=='unchanged');
          diff.replaceChildren();
          for(const item of next.diff||[]){
            const span=document.createElement('span');
            span.className=item.kind===1?'insertion':item.kind===2?'deletion':'equal';
            span.textContent=item.text;
            diff.appendChild(span);
          }
          requestAnimationFrame(()=>requestAnimationFrame(()=>{
            reportScrollMetrics();
            if(next.mode==='unchanged')chrome.webview.postMessage('unchanged-painted');
          }));
        };
        window.ghostEditScrollTo=(top)=>{diff.scrollTop=top};
        window.ghostEditSetState(state);
        window.ghostEditDismiss=()=>card.classList.add('leaving');
        </script></body></html>
        """;

    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint inputCount, NativeInput[] inputs, int inputSize);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? moduleName);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr newValue);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X; public int Y; public NativePoint(int x, int y) { X=x;Y=y; } }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left; public int Top; public int Right; public int Bottom; public NativeRect(int l,int t,int r,int b){Left=l;Top=t;Right=r;Bottom=b;} }
    [StructLayout(LayoutKind.Sequential)] private struct MouseHookData { public NativePoint Point; public uint MouseData; public uint Flags; public uint Time; public IntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeInput { public uint Type; public NativeInputUnion Union; }
    [StructLayout(LayoutKind.Explicit, Size = 32)] private struct NativeInputUnion { [FieldOffset(0)] public NativeKeyboardInput Keyboard; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeKeyboardInput { public ushort VirtualKey; public ushort ScanCode; public uint Flags; public uint Time; public UIntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct MonitorInfo { public int Size; public NativeRect Monitor; public NativeRect Work; public uint Flags; }
}



