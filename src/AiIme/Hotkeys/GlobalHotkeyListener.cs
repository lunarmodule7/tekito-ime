using System.Windows.Interop;
using AiIme.Native;

namespace AiIme.Hotkeys;

public sealed class GlobalHotkeyListener : IDisposable
{
    private const int HotkeyId = 0xA1F5;
    private readonly HwndSource _source;
    private bool _registered;

    public event Action? Pressed;

    public GlobalHotkeyListener()
    {
        // HWND_MESSAGE (-3): a message-only window. It never becomes visible, but it
        // still pumps WM_HOTKEY through the WPF Dispatcher's message loop like any window.
        var parameters = new HwndSourceParameters("AiIme.HotkeyWindow")
        {
            WindowStyle = 0,
            ExtendedWindowStyle = 0,
            ParentWindow = new IntPtr(-3),
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public void Register(HotkeySpec hotkey)
    {
        Unregister();
        _registered = NativeMethods.RegisterHotKey(_source.Handle, HotkeyId, hotkey.Modifiers, hotkey.VirtualKey);
        if (!_registered)
        {
            var error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            throw new InvalidOperationException(
                $"ホットキーの登録に失敗しました。他のアプリと競合している可能性があります。(Win32 error {error})");
        }
    }

    public void Unregister()
    {
        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, HotkeyId);
            _registered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
