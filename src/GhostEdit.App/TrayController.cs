using System.IO;
using System.Net.Http;
using System.Drawing.Drawing2D;
using System.Windows;
using GhostEdit.App.Configuration;
using GhostEdit.App.Localization;
using GhostEdit.App.Platform;
using GhostEdit.App.Views;
using GhostEdit.Core.Corrections;
using GhostEdit.Core.Configuration;
using Forms = System.Windows.Forms;

namespace GhostEdit.App;

public sealed class TrayController : IDisposable
{
    private readonly SettingsStore _store = new();
    private readonly GlobalHotkeyService _hotkey = new();
    private readonly ApplicationOperationRegistry _settingsOperations = new();
    private readonly Forms.NotifyIcon _tray;
    private readonly System.Drawing.Icon _trayIcon;
    private UserSettings _settings;
    private SettingsWindow? _settingsWindow;
    private CorrectionFloater? _floater;
    private readonly ActiveCorrectionLifetime _activeCorrection = new();
    private readonly RequestGeneration _generation = new();
    private bool _disposed;
    private bool _shutdownStarted;
    private bool _startupApplied;
    private string? _startupError;

    public TrayController()
    {
        _settings = _store.Load();
        try
        {
            StartupRegistration.SetEnabled(_settings.LaunchAtStartup);
            _startupApplied = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            _startupError = AppText.Get("Startup setting could not be applied.", _settings.InterfaceLanguage);
        }
        var executable = Environment.ProcessPath ?? typeof(TrayController).Assembly.Location;
        _trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(executable)
            ?? (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
        var dark = IsDarkMode();
        var contextMenu = CreateContextMenu(
            _trayIcon,
            OpenSettings,
            () => ExitRequested?.Invoke(this, EventArgs.Empty),
            dark,
            _settings.InterfaceLanguage);

        _tray = new Forms.NotifyIcon
        {
            Icon = _trayIcon,
            Text = "GhostEdit",
            Visible = true,
            ContextMenuStrip = contextMenu,
        };
        _tray.DoubleClick += (_, _) => OpenSettings();
        _hotkey.HotkeyPressed += OnHotkeyPressed;
    }

    public event EventHandler? ExitRequested;

    public void Start()
    {
        if (!_hotkey.TrySet(_settings.HotkeyModifiers, _settings.HotkeyVirtualKey, out var error))
            _tray.ShowBalloonTip(4500, AppText.Get("GhostEdit shortcut unavailable", _settings.InterfaceLanguage), error, Forms.ToolTipIcon.Warning);
        else if (!_startupApplied)
            _tray.ShowBalloonTip(4500, AppText.Get("GhostEdit startup setting", _settings.InterfaceLanguage), _startupError ?? AppText.Get("Startup setting could not be applied.", _settings.InterfaceLanguage), Forms.ToolTipIcon.Warning);
    }

    private void OnHotkeyPressed(object? sender, EventArgs e)
    {
        if (_shutdownStarted || _activeCorrection.IsRunning) return;
        if (_settingsWindow is { IsVisible: true }) _settingsWindow.Hide();
        _floater?.Close();

        var selectionWindow = GetAncestor(GetForegroundWindow(), GaRoot);
        var read = SelectionReader.ReadFocusedSelection();
        if (read.Status != SelectionReadStatus.Success || read.Selection is null)
        {
            ShowError(AppText.Get(read.Error ?? "Select text first, then press the correction shortcut.", _settings.InterfaceLanguage));
            return;
        }

        if (string.IsNullOrWhiteSpace(read.Selection.Text))
        {
            ShowError(AppText.Get("Select text first, then press the correction shortcut.", _settings.InterfaceLanguage));
            return;
        }
        var serviceProfile = _settings.AiServices.FirstOrDefault(s => s.Id == _settings.DefaultServiceId);
        if (serviceProfile is null || !serviceProfile.Enabled)
        {
            ShowError(AppText.Get("Configure an AI service in Settings first.", _settings.InterfaceLanguage));
            return;
        }
        var apiKey = _store.ReadServiceApiKey(serviceProfile);

        var id = _generation.Begin();
        var settings = _settings;
        _floater = new CorrectionFloater(_settings.FloaterOpacity, _settings.InterfaceLanguage);
        _floater.ShowLoading(read.Selection, () => CancelRequest(id), selectionWindow);
        DiagnosticLogger.Write(settings.DiagnosticLogging, "correction.started");
        _ = _activeCorrection.Start(token => RunCorrectionAsync(read.Selection.Text, id, token, settings, serviceProfile, apiKey));
    }

    private async Task RunCorrectionAsync(string text, long id, CancellationToken cancellationToken, UserSettings settings, AiServiceProfile serviceProfile, string apiKey)
    {
        try
        {
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var provider = EasyDictProviderFactory.Create(http, serviceProfile, apiKey,
                new CorrectionPromptOptions(settings.TargetLanguage, settings.TonePreset, settings.CustomPrompt),
                TimeSpan.FromSeconds(settings.RequestTimeoutSeconds));
            var workflow = new CorrectionWorkflow(provider);
            var result = await workflow.CorrectAsync(new CorrectionRequest(text, TimeSpan.FromSeconds(settings.RequestTimeoutSeconds)), cancellationToken);
            if (!_generation.IsCurrent(id) || cancellationToken.IsCancellationRequested) return;

            if (result.IsUnchanged) _floater?.ShowUnchanged();
            else _floater?.ShowEdited(result.CorrectedText, result.Diff);
            OnCorrectionSucceeded(settings, result.IsUnchanged);
        }
        catch (OperationCanceledException)
        {
            // The user closed the pending floater or the application is shutting down.
            DiagnosticLogger.Write(settings.DiagnosticLogging, "correction.cancelled");
        }
        catch (CorrectionException ex)
        {
            if (_generation.IsCurrent(id) && !cancellationToken.IsCancellationRequested)
            {
                DiagnosticLogger.Write(settings.DiagnosticLogging, "correction.failed");
                _floater?.ShowError(AppText.LocalizeCorrectionError(ex.Message, settings.InterfaceLanguage));
            }
        }
        catch
        {
            if (_generation.IsCurrent(id) && !cancellationToken.IsCancellationRequested)
            {
                DiagnosticLogger.Write(settings.DiagnosticLogging, "correction.failed");
                _floater?.ShowError(AppText.Get("Correction failed. Check your AI service settings and try again.", settings.InterfaceLanguage));
            }
        }
    }

    private void CancelRequest(long id)
    {
        if (!_generation.IsCurrent(id)) return;
        _generation.Invalidate();
        _activeCorrection.Cancel();
    }

    private void OnCorrectionSucceeded(UserSettings settings, bool unchanged)
    {
        DiagnosticLogger.Write(settings.DiagnosticLogging, unchanged ? "correction.unchanged" : "correction.corrected");
        if (!unchanged && settings.PlaySoundOnSuccess) PlayGlassLikeSuccessSound();
        if (settings.NotifyOnSuccess)
            _tray.ShowBalloonTip(3000, "GhostEdit", AppText.Get(unchanged ? "No changes needed." : "Correction is ready to copy.", settings.InterfaceLanguage), Forms.ToolTipIcon.Info);
    }

    private static void PlayGlassLikeSuccessSound()
    {
        // Use Windows' gentle notification sound, which is closer to macOS Glass
        // than the louder Asterisk alert. Fall back if this sound alias is unset.
        if (!PlaySound("Notification.Default", IntPtr.Zero, PlaySoundAlias | PlaySoundAsync))
            System.Media.SystemSounds.Asterisk.Play();
    }

    private const uint PlaySoundAsync = 0x0001;
    private const uint PlaySoundAlias = 0x00010000;
    [System.Runtime.InteropServices.DllImport("winmm.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool PlaySound(string sound, IntPtr module, uint flags);

    private void ShowError(string message)
    {
        _floater?.Close();
        _floater = new CorrectionFloater(_settings.FloaterOpacity, _settings.InterfaceLanguage);
        _floater.ShowError(message);
    }

    private void OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }
        if (_shutdownStarted) return;
        _settingsWindow = new SettingsWindow(_store, _hotkey, _settings, settings =>
        {
            var languageChanged = _settings.InterfaceLanguage != settings.InterfaceLanguage;
            _settings = settings;
            if (languageChanged) RefreshTrayMenuLanguage();
        },
            operationRegistry: _settingsOperations);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private const uint GaRoot = 2;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    private void RefreshTrayMenuLanguage()
    {
        var previous = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = CreateContextMenu(
            _trayIcon,
            OpenSettings,
            () => ExitRequested?.Invoke(this, EventArgs.Empty),
            IsDarkMode(),
            _settings.InterfaceLanguage);
        previous?.Dispose();
    }

    public async Task ShutdownAsync(TimeSpan timeout)
    {
        if (_disposed || _shutdownStarted) return;
        _shutdownStarted = true;
        _tray.Visible = false;
        _generation.Invalidate();
        _floater?.Close();
        _settingsWindow?.Close();
        try
        {
            await Task.WhenAll(
                _activeCorrection.CancelAndWaitAsync(timeout),
                _settingsOperations.CancelAndWaitAsync(timeout)).WaitAsync(timeout);
        }
        catch (OperationCanceledException) { }
        catch (TimeoutException) { DiagnosticLogger.Write(_settings.DiagnosticLogging, "shutdown.correction_timeout"); }
        catch { DiagnosticLogger.Write(_settings.DiagnosticLogging, "shutdown.correction_error"); }
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _generation.Invalidate();
        _activeCorrection.Cancel();
        _settingsOperations.CancelAll();
        _floater?.Close();
        _settingsWindow?.Close();
        _hotkey.HotkeyPressed -= OnHotkeyPressed;
        _hotkey.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _trayIcon.Dispose();
    }

    private static void ApplyRoundedMenuRegion(Forms.ContextMenuStrip menu)
    {
        if (menu.Width <= 0 || menu.Height <= 0) return;
        var path = new GraphicsPath();
        var radius = 10;
        var diameter = radius * 2;
        path.AddArc(0, 0, diameter, diameter, 180, 90);
        path.AddArc(menu.Width - diameter - 1, 0, diameter, diameter, 270, 90);
        path.AddArc(menu.Width - diameter - 1, menu.Height - diameter - 1, diameter, diameter, 0, 90);
        path.AddArc(0, menu.Height - diameter - 1, diameter, diameter, 90, 90);
        path.CloseFigure();
        menu.Region = new System.Drawing.Region(path);
        path.Dispose();
    }

    internal static Forms.ContextMenuStrip CreateContextMenu(
        System.Drawing.Icon trayIcon,
        Action openSettings,
        Action exit,
        bool dark,
        string interfaceLanguage = AppText.SystemLanguage)
    {
        var contextMenu = new Forms.ContextMenuStrip
        {
            BackColor = dark ? System.Drawing.Color.FromArgb(255, 35, 35, 39) : System.Drawing.Color.FromArgb(255, 255, 255, 255),
            ForeColor = dark ? System.Drawing.Color.FromArgb(255, 237, 237, 241) : System.Drawing.Color.FromArgb(255, 28, 28, 33),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Padding = new Forms.Padding(4),
            Font = new System.Drawing.Font("Segoe UI", 9.5f),
            Renderer = new GhostEditMenuRenderer(dark),
        };
        contextMenu.Items.Add(new Forms.ToolStripMenuItem(AppText.Get("Settings", interfaceLanguage), trayIcon.ToBitmap(), (_, _) => openSettings())
        {
            Padding = new Forms.Padding(10, 7, 10, 7),
            ImageScaling = Forms.ToolStripItemImageScaling.SizeToFit,
        });
        contextMenu.Items.Add(new Forms.ToolStripMenuItem(AppText.Get("Exit", interfaceLanguage), null, (_, _) => exit())
        {
            Padding = new Forms.Padding(10, 7, 10, 7),
        });
        contextMenu.Opened += (_, _) => ApplyRoundedMenuRegion(contextMenu);
        contextMenu.Closed += (_, _) =>
        {
            contextMenu.Region?.Dispose();
            contextMenu.Region = null;
        };
        return contextMenu;
    }

    private static bool IsDarkMode()
    {
        try
        {
            var value = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return value is int light && light == 0;
        }
        catch (System.Security.SecurityException) { return false; }
    }

    private sealed class GhostEditMenuRenderer : Forms.ToolStripProfessionalRenderer
    {
        private readonly System.Drawing.Color _surface;
        private readonly System.Drawing.Color _hover;
        private readonly System.Drawing.Color _line;

        public GhostEditMenuRenderer(bool dark)
        {
            _surface = dark ? System.Drawing.Color.FromArgb(255, 35, 35, 39) : System.Drawing.Color.FromArgb(255, 255, 255, 255);
            _hover = dark ? System.Drawing.Color.FromArgb(255, 54, 54, 61) : System.Drawing.Color.FromArgb(255, 244, 244, 247);
            _line = dark ? System.Drawing.Color.FromArgb(255, 51, 51, 57) : System.Drawing.Color.FromArgb(255, 227, 227, 232);
        }

        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(_surface);
        }

        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new System.Drawing.Pen(_line);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed) return;
            var bounds = new System.Drawing.Rectangle(3, e.Item.Bounds.Y + 1, e.Item.Bounds.Width - 6, e.Item.Bounds.Height - 2);
            using var path = new GraphicsPath();
            var radius = 7;
            var diameter = radius * 2;
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            using var brush = new System.Drawing.SolidBrush(_hover);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
        }
    }
}
