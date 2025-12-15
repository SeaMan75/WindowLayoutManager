using System.Diagnostics;
using System.Windows;

public class TrayIcon
{
    private NotifyIcon _notifyIcon;

    public TrayIcon()
    {
        _notifyIcon = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Visible = true,
            Text = "Window Layout Manager"
        };

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Создать профиль", null, OnCreateProfile);
        contextMenu.Items.Add("Настройки", null, OnOpenSettings);
        contextMenu.Items.Add("Выход", null, OnExit);
        _notifyIcon.ContextMenuStrip = contextMenu;
    }

    private void OnCreateProfile(object? sender, EventArgs e)
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("Название профиля:", "Новый профиль", "Рабочий стол");
        var hotkey = Microsoft.VisualBasic.Interaction.InputBox("Хоткей (Ctrl+Alt+1):", "Хоткей", "Ctrl+Alt+1");
        if (!string.IsNullOrEmpty(name))
        {
            App.CreateProfileFromCurrent(name, hotkey);
            MessageBox.Show("Профиль сохранён!");
        }
    }

    private void OnOpenSettings(object? sender, EventArgs e)
    {
        // Можно открыть JSON в блокноте
        Process.Start("notepad.exe", App.ConfigFile);
    }

    private void OnExit(object? sender, EventArgs e)
    {
        _notifyIcon.Visible = false;
        Application.Current.Shutdown();
    }
}