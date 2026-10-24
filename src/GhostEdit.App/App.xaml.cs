using System.Windows;
using Microsoft.Web.WebView2.Core;
using GhostEdit.App.Configuration;
using GhostEdit.App.Localization;
using WpfMessageBox = System.Windows.MessageBox;

namespace GhostEdit.App;

public partial class App : System.Windows.Application
{
    private TrayController? _controller;
    private Mutex? _singleInstanceMutex;
    private bool _shutdownInProgress;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var interfaceLanguage = new SettingsStore().Load().InterfaceLanguage;

        _singleInstanceMutex = new Mutex(initiallyOwned: true, "Local\\GhostEdit.Windows.Singleton", out var createdNew);
        if (!createdNew)
        {
            WpfMessageBox.Show(AppText.Get("GhostEdit is already running in the notification area.", interfaceLanguage), "GhostEdit", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (Exception)
        {
            WpfMessageBox.Show(
                AppText.Get("GhostEdit requires the Microsoft Edge WebView2 Evergreen Runtime. Install it, then start GhostEdit again.", interfaceLanguage),
                AppText.Get("GhostEdit runtime required", interfaceLanguage), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        _controller = new TrayController();
        _controller.ExitRequested += OnExitRequested;
        _controller.Start();
    }

    private async void OnExitRequested(object? sender, EventArgs e)
    {
        if (_shutdownInProgress) return;
        _shutdownInProgress = true;
        try { if (_controller is not null) await _controller.ShutdownAsync(TimeSpan.FromSeconds(8)); }
        finally { Shutdown(); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_controller is not null)
        {
            _controller.ExitRequested -= OnExitRequested;
            _controller.Dispose();
        }
        if (_singleInstanceMutex is not null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); }
            catch (ApplicationException) { }
            _singleInstanceMutex.Dispose();
        }
        base.OnExit(e);
    }
}
