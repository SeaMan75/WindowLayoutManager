using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class WindowManager
{
    public const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public static List<WindowInfo> GetAllWindows()
    {
        var windows = new List<WindowInfo>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(process.MainWindowTitle))
                {
                    var title = new StringBuilder(256);
                    GetWindowText(process.MainWindowHandle, title, 256);
                    var className = new StringBuilder(256);
                    GetClassName(process.MainWindowHandle, className, 256);

                    windows.Add(new WindowInfo
                    {
                        Handle = process.MainWindowHandle,
                        Title = title.ToString(),
                        ClassName = className.ToString(),
                        ProcessName = process.ProcessName,
                        ExecutablePath = process.MainModule?.FileName ?? ""
                    });
                }
            }
            catch { /* игнорируем доступ */ }
        }
        return windows;
    }

    public static IntPtr FindWindowByDefinition(WindowDefinition def)
    {
        foreach (var win in GetAllWindows())
        {
            bool match = true;
            if (!string.IsNullOrEmpty(def.ProcessName) && win.ProcessName != def.ProcessName) match = false;
            if (!string.IsNullOrEmpty(def.WindowTitle) && !win.Title.Contains(def.WindowTitle)) match = false;
            if (!string.IsNullOrEmpty(def.WindowClass) && win.ClassName != def.WindowClass) match = false;
            if (match) return win.Handle;
        }
        return IntPtr.Zero;
    }

    public static void ApplyPlacement(IntPtr hWnd, WindowPlacement placement)
    {
        ShowWindow(hWnd, SW_RESTORE);
        MoveWindow(hWnd, placement.X, placement.Y, placement.Width, placement.Height, true);
        SetForegroundWindow(hWnd);
    }
}

public class WindowInfo
{
    public IntPtr Handle { get; set; }
    public string Title { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string ProcessName { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
}