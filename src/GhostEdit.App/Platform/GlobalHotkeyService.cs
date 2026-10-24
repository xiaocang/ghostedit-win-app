using System.Runtime.InteropServices;
using System.Windows.Interop;
using GhostEdit.App.Configuration;

namespace GhostEdit.App.Platform;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private static int _nextId = 80;
    private readonly HwndSource _source;
    private int _registeredId;
    private bool _disposed;

    public event EventHandler? HotkeyPressed;
    public uint Modifiers { get; private set; }
    public uint VirtualKey { get; private set; }

    public GlobalHotkeyService()
    {
        var parameters = new HwndSourceParameters("GhostEdit.HotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW
            PositionX = -32000,
            PositionY = -32000,
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WindowProc);
    }

    public bool TrySet(uint modifiers, uint virtualKey, out string error)
        => TrySetTransactional(modifiers, virtualKey, static () => true, out error);

    public bool TrySetTransactional(uint modifiers, uint virtualKey, Func<bool> persist, out string error)
    {
        ArgumentNullException.ThrowIfNull(persist);
        if (_registeredId != 0 && Modifiers == modifiers && VirtualKey == virtualKey)
        {
            if (persist())
            {
                error = "";
                return true;
            }
            error = "Settings could not be saved. The previous shortcut is unchanged.";
            return false;
        }
        var id = Interlocked.Increment(ref _nextId);
        if (!RegisterHotKey(_source.Handle, id, modifiers | HotkeyDefaults.ModNoRepeat, virtualKey))
        {
            error = "That shortcut is already in use. The previous shortcut is unchanged.";
            return false;
        }

        bool persisted;
        try
        {
            persisted = persist();
        }
        catch
        {
            UnregisterHotKey(_source.Handle, id);
            throw;
        }
        if (!persisted)
        {
            UnregisterHotKey(_source.Handle, id);
            error = "Settings could not be saved. The previous shortcut is unchanged.";
            return false;
        }

        if (_registeredId != 0) UnregisterHotKey(_source.Handle, _registeredId);
        _registeredId = id;
        Modifiers = modifiers;
        VirtualKey = virtualKey;
        error = "";
        return true;
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == _registeredId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }
        return IntPtr.Zero;
    }

    public static string Format(uint modifiers, uint virtualKey)
    {
        var parts = new List<string>();
        if ((modifiers & HotkeyDefaults.ModControl) != 0) parts.Add("Ctrl");
        if ((modifiers & HotkeyDefaults.ModShift) != 0) parts.Add("Shift");
        if ((modifiers & HotkeyDefaults.ModAlt) != 0) parts.Add("Alt");
        if ((modifiers & HotkeyDefaults.ModWin) != 0) parts.Add("Win");
        var key = System.Windows.Input.KeyInterop.KeyFromVirtualKey((int)virtualKey);
        parts.Add(key.ToString());
        return string.Join(" + ", parts);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_registeredId != 0) UnregisterHotKey(_source.Handle, _registeredId);
        _source.RemoveHook(WindowProc);
        _source.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
