using NHotkey.Wpf;
using WindowLayoutManager;

public class HotkeyService
{
    private readonly Dictionary<string, Action> _actions = new();

    public void RegisterProfiles(List<MainWindow.WindowProfile> profiles, Action<MainWindow.WindowProfile> handler)
    {
        // Удаляем все старые хоткеи
        foreach (var key in _actions.Keys.ToList())
        {
            try
            {
                HotkeyManager.Current.Remove(key);
            }
            catch { /* игнорируем */ }
        }

        _actions.Clear();

        foreach (var profile in profiles)
        {
            var p = profile; // захват переменной
            try
            {
                this.AddHotkey(profile.Hotkey, profile.Id, (sender, e) =>
                {
                    if (_actions.TryGetValue(e.Name, out var action))
                        action?.Invoke();
                });

                // Сохраняем действие по ID профиля
                _actions[p.Id] = () => handler(p);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка регистрации хоткея {p.Id}: {ex.Message}");
            }
        }
    }

    public void UnregisterAll()
    {
        // Удаляем все хоткеи
        foreach (var key in _actions.Keys.ToList())
        {
            try
            {
                HotkeyManager.Current.Remove(key);
            }
            catch { /* игнорируем */ }
        }

        _actions.Clear();
    }
}