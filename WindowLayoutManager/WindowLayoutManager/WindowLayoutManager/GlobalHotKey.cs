using System;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

public static class GlobalHotKey
{
    public delegate void HotkeyPressedHandler();

    private static HwndSource _source;
    private static int _currentId = 0;
    private static readonly Dictionary<int, HotkeyPressedHandler> _handlers = new();

    private const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public static void RegisterHotKey(System.Windows.Window window, Key key, ModifierKeys modifiers, HotkeyPressedHandler handler)
    {
        if (_source == null)
        {
            var helper = new WindowInteropHelper(window);
            _source = HwndSource.FromHwnd(helper.Handle);
            _source.AddHook(HwndHook);
        }

        var id = ++_currentId;
        _handlers[id] = handler;

        uint modifier = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) modifier |= 0x0002;
        if (modifiers.HasFlag(ModifierKeys.Alt)) modifier |= 0x0001;
        if (modifiers.HasFlag(ModifierKeys.Shift)) modifier |= 0x0004;
        if (modifiers.HasFlag(ModifierKeys.Windows)) modifier |= 0x0008;

        var vk = KeyInterop.VirtualKeyFromKey(key);
        RegisterHotKey(_source.Handle, id, modifier, (uint)vk);
    }

    public static void UnregisterAll()
    {
        if (_source != null)
        {
            foreach (var id in _handlers.Keys)
                UnregisterHotKey(_source.Handle, id);
            _handlers.Clear();
        }
    }

    private static IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_handlers.TryGetValue(id, out var handler))
                handler();
            handled = true;
        }
        return IntPtr.Zero;
    }
}