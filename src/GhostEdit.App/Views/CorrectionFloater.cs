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
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image = System.Windows.Controls.Image;

namespace GhostEdit.App.Views;

public sealed class CorrectionFloater : Window
{
    private const int WmMouseActivate = 0x0021;
    private const int MaNoActivate = 3;
    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMButtonDown = 0x0207;
    private const int WmXButtonDown = 0x020B;
    private const int SwpNoActivate = 0x0010;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly WebView2 _webView;
    private readonly TextBlock _fallbackText;
    private readonly Border _loadingOverlay;
    private readonly LowLevelMouseProc _mouseProc;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _closeTimer;
    private Action? _onCancel;
    private string? _correctedText;
    private SelectedText? _selection;
    private readonly double _backgroundOpacity;
    private readonly string _interfaceLanguage;
    private IntPtr _mouseHook;
    private bool _isLoading;
    private bool _dismissed;
    private bool _initialNavigationRequested;
    private bool _documentReady;
    private long _loadingStartedAt;
    private TranslateTransform? _loadingBob;

    public CorrectionFloater(double backgroundOpacity = 0.10, string interfaceLanguage = AppText.SystemLanguage)
    {
        _backgroundOpacity = double.IsFinite(backgroundOpacity) ? Math.Clamp(backgroundOpacity, 0.10, 1.0) : 0.10;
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

        _webView = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.Transparent };
        var ghostImage = new BitmapImage(new Uri("pack://application:,,,/GhostEdit.App;component/assets/ghostedit.png", UriKind.Absolute));
        var loadingGhost = new Image { Source = ghostImage, Width = 24, Height = 24, Stretch = System.Windows.Media.Stretch.Uniform };
        _loadingOverlay = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)Math.Round(_backgroundOpacity * 255), 250, 248, 242)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(96, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = loadingGhost,
            Visibility = Visibility.Collapsed,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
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
        var content = new Grid();
        content.Children.Add(_webView);
        content.Children.Add(_fallbackText);
        content.Children.Add(_loadingOverlay);
        Content = content;
        _webView.Loaded += InitializeWebView;
        SourceInitialized += OnSourceInitialized;
        Closed += OnClosed;

        _mouseProc = MouseHookProc;
        _timer = new DispatcherTimer(DispatcherPriority.Background);
        _timer.Tick += (_, _) => Dismiss(userInitiated: false);
        _closeTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(140) };
        _closeTimer.Tick += (_, _) =>
        {
            _closeTimer.Stop();
            Close();
        };
    }

    public void ShowLoading(SelectedText? selection, Action onCancel)
    {
        _selection = selection;
        _isLoading = true;
        _onCancel = onCancel;
        _correctedText = null;
        _loadingStartedAt = Environment.TickCount64;
        SetFloaterSize(38, 38);
        SetPlacement(selection);
        ShowLoadingOverlay();
        Show();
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
        StartAutoDismiss(TimeSpan.FromSeconds(1.2));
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
        var formatted = Measure(message, 210, 13, FontWeights.Medium);
        SetFloaterSize(180, Math.Clamp(Math.Ceiling(formatted.Height + 10), 36, 72));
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
        if (!string.Equals(args.TryGetWebMessageAsString(), "copy", StringComparison.Ordinal) || _correctedText is null)
            return;
        try
        {
            System.Windows.Clipboard.SetText(_correctedText, System.Windows.TextDataFormat.UnicodeText);
            _webView.CoreWebView2.ExecuteScriptAsync("window.ghostEditCopied && window.ghostEditCopied()");
        }
        catch
        {
            ShowError(AppText.Get("Could not copy. Try again.", _interfaceLanguage));
        }
    }

    private void SetState(FloaterState state)
    {
        _currentState = state;
        NavigateCurrent();
    }

    private void ShowLoadingOverlay()
    {
        _loadingOverlay.Visibility = Visibility.Visible;
        if (!SystemParameters.ClientAreaAnimation) return;
        _loadingBob = new TranslateTransform();
        _loadingOverlay.Child!.RenderTransform = _loadingBob;
        _loadingBob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5, 5, TimeSpan.FromMilliseconds(520))
        {
            AutoReverse = true,
            RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        });
        _loadingOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(520))
        {
            AutoReverse = true,
            RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
        });
    }

    private async void OnDocumentReady(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
    {
        _documentReady = true;
        await ApplyCurrentStateAsync();
        var remaining = Math.Max(0, 220 - (Environment.TickCount64 - _loadingStartedAt));
        if (remaining > 0) await Task.Delay((int)remaining);
        _loadingOverlay.BeginAnimation(OpacityProperty, null);
        _loadingBob?.BeginAnimation(TranslateTransform.YProperty, null);
        _loadingBob = null;
        _loadingOverlay.Child!.RenderTransform = Transform.Identity;
        _loadingOverlay.Visibility = Visibility.Collapsed;
    }

    private void EnsureVisible()
    {
        if (IsVisible) return;
        SetPlacement(_selection);
        Show();
        StartOutsideClickMonitor();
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
        CopyLabel = AppText.Get("Copy corrected text", _interfaceLanguage),
        CopiedLabel = AppText.Get("Copied", _interfaceLanguage),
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
        const double ghost = 18, gap = 6, button = 24, horizontalPadding = 18, textButtonGap = 4;
        var maxTextWidth = Math.Max(48, Math.Min(420, maxWidth - ghost - gap - button - horizontalPadding - textButtonGap));
        var text = string.Concat(diff.Select(segment => segment.Text));
        var formatted = Measure(text, maxTextWidth, 16, FontWeights.Normal);
        var textWidth = Math.Min(maxTextWidth, Math.Max(24, Math.Ceiling(formatted.WidthIncludingTrailingWhitespace)));
        var textHeight = Math.Max(21, Math.Ceiling(formatted.Height + 2));
        var desiredWidth = ghost + gap + textWidth + textButtonGap + button + horizontalPadding + 4;
        var desiredHeight = Math.Max(26, textHeight + 10);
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
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source?.AddHook(WindowProc);
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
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
        if (code >= 0 && IsButtonDown(message))
        {
            var point = Marshal.PtrToStructure<MouseHookData>(data).Point;
            if (!GetWindowRect(new WindowInteropHelper(this).Handle, out var rect) ||
                point.X < rect.Left || point.X >= rect.Right || point.Y < rect.Top || point.Y >= rect.Bottom)
            {
                Dispatcher.BeginInvoke(() => Dismiss(userInitiated: true));
            }
        }
        return CallNextHookEx(_mouseHook, code, message, data);
    }

    private static bool IsButtonDown(IntPtr message) => message.ToInt32() is
        WmLButtonDown or WmRButtonDown or WmMButtonDown or WmXButtonDown;

    private void Dismiss(bool userInitiated)
    {
        if (_dismissed) return;
        _dismissed = true;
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
        _timer.Stop();
        _closeTimer.Stop();
        _loadingOverlay.BeginAnimation(OpacityProperty, null);
        _loadingBob?.BeginAnimation(TranslateTransform.YProperty, null);
        _loadingBob = null;
        if (_loadingOverlay.Child is UIElement child)
            child.RenderTransform = Transform.Identity;
        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
        _webView.Dispose();
    }

    private sealed record FloaterState(string Mode, string Message, IReadOnlyList<DiffSegment> Diff, double BackgroundOpacity = 0.10, bool ReduceMotion = false,
        string CopyLabel = "Copy corrected text", string CopiedLabel = "Copied");

    private const string Html = """
        <!doctype html><html><head><meta charset="utf-8"><style>
        html,body{margin:0;width:100%;height:100%;background:transparent;font:15px 'Segoe UI',sans-serif;color:#171717;overflow:hidden}
        :root{--ghost-neutral:#383b44;--ghost-cutout:#faf8f2}body{display:grid;grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(0,1fr);place-items:center}.card{box-sizing:border-box;width:100%;min-width:0;max-width:100%;height:100%;min-height:28px;max-height:100%;padding:5px 8px;border-radius:6px;border:1px solid rgba(255,255,255,.35);background:rgba(250,248,242,var(--card-alpha,.10));box-shadow:0 3px 12px rgba(0,0,0,.18);display:flex;align-items:center;gap:6px;opacity:1;transform:translateY(0) scale(1);animation:arrive .22s cubic-bezier(.2,.8,.2,1) both}
        .ghost{width:18px;height:18px;flex:none}.message{font-size:14px;line-height:1.45}.diff{box-sizing:border-box;width:0;flex:1 1 0;min-width:0;max-width:100%;min-height:0;max-height:100%;overflow-x:auto;overflow-y:auto;line-height:1.45;font-size:16px;white-space:pre-wrap;overflow-wrap:normal;word-break:normal;hyphens:none;user-select:none}.equal{color:#202124}.deletion{color:#c62828;text-decoration:line-through}.insertion{color:#188038}.copy{box-sizing:border-box;width:24px;height:24px;padding:2px;border:0;border-radius:6px;background:transparent;color:#62666c;cursor:pointer;display:grid;place-items:center;flex:none;transition:background-color .13s,transform .13s,color .13s}.copy[hidden]{display:none}.copy svg{display:block;width:18px;height:18px}.copy:hover{background:rgba(0,0,0,.07)}.copy:active{background:rgba(0,0,0,.12);transform:scale(.93)}
        .card.loading{padding:3px}.card.loading .ghost{width:20px;height:20px;animation:bob .7s ease-in-out infinite alternate}@keyframes bob{to{transform:translateY(-5px)}}.card.unchanged{padding:3px 4px;gap:2px}.card.failed{padding:5px 7px 5px 8px;gap:6px}.card.failed .ghost{width:16px;height:16px}.card.failed .message{color:#c62828;font-size:13px;font-weight:500;max-width:210px;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3;overflow:hidden}.copy[hidden],#message:empty,#diff:empty,#check[hidden]{display:none}.card.unchanged .check{display:block}.check{width:13px;height:13px;color:#188038;flex:none}.card.edited{border-radius:7px}.card.loading,.card.unchanged,.card.failed{box-shadow:0 3px 12px rgba(0,0,0,.12)}
        @keyframes arrive{from{opacity:0;transform:translateY(4px) scale(.96)}to{opacity:1;transform:none}}.card.leaving{opacity:0;transform:translateY(-3px) scale(.98);transition:opacity .14s cubic-bezier(.2,.8,.2,1),transform .14s cubic-bezier(.2,.8,.2,1)}body.reduce-motion *,body.reduce-motion *::before,body.reduce-motion *::after{animation:none!important;transition:none!important}
        @media(prefers-color-scheme:dark){:root{--ghost-neutral:#f0f1f5;--ghost-cutout:#24262d}body{color:#f3f4f8}.card{background:rgba(37,38,43,var(--card-alpha,.10));border-color:rgba(255,255,255,.16)}.equal{color:#f1f2f5}.message{color:#f1f2f5}}
        </style></head><body><main id="card" class="card"><span id="ghost" class="ghost"></span><svg id="check" class="check" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" hidden><path d="m3 8.3 3.1 3.1L13 4.7"/></svg><div id="message" class="message"></div><div id="diff" class="diff"></div><button id="copy" class="copy" aria-label="Copy corrected text" title="Copy"><svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="5.4" y="2.3" width="8.1" height="10.7" rx="1.2"/><path d="M10.5 5.1H3.8a1.4 1.4 0 0 0-1.4 1.4v6.8a1.4 1.4 0 0 0 1.4 1.4h5.5a1.4 1.4 0 0 0 1.4-1.4V7.8"/></svg></button></main>
        <script>
        let state=__STATE_JSON__;const card=document.getElementById('card');const message=document.getElementById('message');const diff=document.getElementById('diff');const copy=document.getElementById('copy');const check=document.getElementById('check');
        const ghost=(mode)=>{const fill=mode==='edited'?'#5677e8':mode==='failed'?'#d94b4b':'var(--ghost-neutral)';const hole='var(--ghost-cutout)';const glasses=mode==='loading'?'<g fill="none" stroke="'+hole+'" stroke-width="5"><circle cx="34" cy="40" r="12.5"/><circle cx="66" cy="40" r="12.5"/><path d="M46.5 40h7"/></g>':'';const mouth=mode==='failed'?'<path d="M40 66 C46 54 54 54 60 66"/>':mode==='loading'?'<ellipse cx="50" cy="60.5" rx="4.5" ry="3.5" fill="'+hole+'" stroke="none"/>':'<path d="M40 56 C46 70 54 70 60 56"/>';const pencil=mode==='edited'?'<g fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="M93 68 L74 90" stroke="#202124" stroke-width="9"/><path d="M93 68 L99 66" stroke="#f1a33c" stroke-width="7.5"/></g>':'';const eye=mode==='failed'?12:9;const eyeHeight=mode==='failed'?16:14;const drawingSize=mode==='loading'?20:mode==='failed'?14:16;const shineRadius=Math.max(0.8,(drawingSize*(mode==='failed'?0.12:0.09)*0.32))*100/drawingSize/2;const shineY=40-eyeHeight*0.12-shineRadius;const shineLeftX=34-eye*0.05+shineRadius;const shineRightX=66-eye*0.05+shineRadius;return `<svg viewBox="0 0 100 100" aria-hidden="true"><path d="M50 6 C78 6 90 18 90 40 L90 70 C90 86 84 94 74 94 C66 94 64 76 62 76 C58 76 56 94 50 94 C44 94 42 76 38 76 C34 76 32 94 26 94 C16 94 10 86 10 70 L10 40 C10 18 22 6 50 6Z" fill="${fill}"/><ellipse cx="34" cy="40" rx="${eye}" ry="${eyeHeight}" fill="${hole}"/><ellipse cx="66" cy="40" rx="${eye}" ry="${eyeHeight}" fill="${hole}"/><circle cx="${shineLeftX}" cy="${shineY}" r="${shineRadius}" fill="${fill}"/><circle cx="${shineRightX}" cy="${shineY}" r="${shineRadius}" fill="${fill}"/>${glasses}<g fill="none" stroke="${hole}" stroke-width="7" stroke-linecap="round">${mouth}</g>${pencil}</svg>`};
        window.ghostEditSetState=(next)=>{state=next;document.body.className=next.reduceMotion?'reduce-motion':'';card.className='card '+next.mode;card.style.setProperty('--card-alpha',String(next.backgroundOpacity));document.getElementById('ghost').innerHTML=ghost(next.mode);message.textContent=next.message||'';copy.hidden=next.mode!=='edited';copy.style.color='';copy.title=next.copyLabel||'Copy';copy.setAttribute('aria-label',next.copyLabel||'Copy corrected text');copy.innerHTML='<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="5.4" y="2.3" width="8.1" height="10.7" rx="1.2"/><path d="M10.5 5.1H3.8a1.4 1.4 0 0 0-1.4 1.4v6.8a1.4 1.4 0 0 0 1.4 1.4h5.5a1.4 1.4 0 0 0 1.4-1.4V7.8"/></svg>';check.hidden=next.mode!=='unchanged';diff.replaceChildren();for(const item of next.diff||[]){const span=document.createElement('span');span.className=item.kind===1?'insertion':item.kind===2?'deletion':'equal';span.textContent=item.text;diff.appendChild(span)}};
        window.ghostEditSetState(state);
        window.ghostEditCopied=()=>{copy.style.color='#188038';copy.title=state.copiedLabel||'Copied';copy.setAttribute('aria-label',state.copiedLabel||'Copied');copy.innerHTML='<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m3 8.3 3.1 3.1L13 4.7"/></svg>'};window.ghostEditDismiss=()=>card.classList.add('leaving');
        copy.addEventListener('click',()=>chrome.webview.postMessage('copy'));
        </script></body></html>
        """;

    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? moduleName);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X; public int Y; public NativePoint(int x, int y) { X=x;Y=y; } }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left; public int Top; public int Right; public int Bottom; public NativeRect(int l,int t,int r,int b){Left=l;Top=t;Right=r;Bottom=b;} }
    [StructLayout(LayoutKind.Sequential)] private struct MouseHookData { public NativePoint Point; public uint MouseData; public uint Flags; public uint Time; public IntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct MonitorInfo { public int Size; public NativeRect Monitor; public NativeRect Work; public uint Flags; }
}



