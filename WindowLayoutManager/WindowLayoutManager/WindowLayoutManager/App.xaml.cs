using Newtonsoft.Json;
using System.IO;
using System.Windows;

public partial class App : Application
{
    public static string ConfigFile = "WindowLayout.json";
    public static AppSettings Settings { get; private set; } = new();

    public static void LoadSettings()
    {
        if (File.Exists(ConfigFile))
        {
            var json = File.ReadAllText(ConfigFile);
            Settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new();
        }
    }

    public static void SaveSettings()
    {
        var json = JsonConvert.SerializeObject(Settings, Formatting.Indented);
        File.WriteAllText(ConfigFile, json);
    }

    public static void RegisterHotkeys()
    {
        HotkeyManager.UnregisterAll();
        foreach (var profile in Settings.Profiles)
        {
            var p = profile; // захват
            HotkeyManager.RegisterProfileHotkey(p, () => ApplyProfile(p));
        }
    }

    public static void ApplyProfile(WindowProfile profile)
    {
        foreach (var wp in profile.Windows)
        {
            var def = Settings.KnownWindows.FirstOrDefault(d => d.Id == wp.WindowDefinitionId);
            if (def != null)
            {
                var hWnd = WindowManager.FindWindowByDefinition(def);
                if (hWnd != IntPtr.Zero)
                {
                    WindowManager.ApplyPlacement(hWnd, wp);
                }
            }
        }
    }

    public static void CreateProfileFromCurrent(string name, string hotkey)
    {
        var windows = WindowManager.GetAllWindows();
        var profile = new WindowProfile { Name = name, Hotkey = hotkey };

        foreach (var win in windows)
        {
            // Проверяем, есть ли уже такое окно в KnownWindows
            var existing = Settings.KnownWindows.FirstOrDefault(d =>
                d.ProcessName == win.ProcessName &&
                d.WindowTitle == win.Title &&
                d.WindowClass == win.ClassName);

            if (existing == null)
            {
                existing = new WindowDefinition
                {
                    ProcessName = win.ProcessName,
                    WindowTitle = win.Title,
                    WindowClass = win.ClassName,
                    ExecutablePath = win.ExecutablePath
                };
                Settings.KnownWindows.Add(existing);
            }

            // Получаем позицию
            var placement = GetWindowPlacement(win.Handle);
            profile.Windows.Add(new WindowPlacement
            {
                WindowDefinitionId = existing.Id,
                X = placement.X,
                Y = placement.Y,
                Width = placement.Width,
                Height = placement.Height
            });
        }

        Settings.Profiles.Add(profile);
        SaveSettings();
        RegisterHotkeys();
    }

    private static (int X, int Y, int Width, int Height) GetWindowPlacement(IntPtr hWnd)
    {
        // Для упрощения — можно использовать GetWindowRect, но здесь упрощённо
        // В реальности лучше использовать DllImport GetWindowRect
        return (0, 0, 800, 600); // ← ЗАМЕНИТЕ НА РЕАЛЬНОЕ ЧТЕНИЕ!
    }

    private TrayIcon _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        LoadSettings();
        RegisterHotkeys();
        _trayIcon = new TrayIcon(); // ← создаём иконку
        base.OnStartup(e);
    }

}