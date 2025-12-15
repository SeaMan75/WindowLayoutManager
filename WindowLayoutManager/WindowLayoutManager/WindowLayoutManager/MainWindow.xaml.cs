using Gma.System.MouseKeyHook;
using Newtonsoft.Json;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WindowLayoutManager
{
    public partial class MainWindow : Window
    {
        private Hardcodet.Wpf.TaskbarNotification.TaskbarIcon _trayIcon;
        private const string ConfigFile = "WindowLayout.json";
        private AppSettings _settings = new();
        private IKeyboardMouseEvents _hook;
        private IntPtr _currentWindowUnderCursor = IntPtr.Zero;
        private Window _highlightWindow;
        private List<WindowInfo> _selectedWindows = new();
        private bool _isSelecting = false;
        private DispatcherTimer _selectionTimer;

        // Для хоткеев
        private static HwndSource _hotkeySource;
        private static readonly Dictionary<string, Action> _hotkeyActions = new();
        private static int _hotkeyIdCounter = 1;

        public MainWindow()
        {
            InitializeComponent();
            InitializeTrayIcon();
            LoadSettings();
        }

        private void InitializeComponent()
        {
            this.WindowStyle = WindowStyle.None;
            this.ShowInTaskbar = false;
            this.Visibility = Visibility.Hidden;
        }

        #region WinAPI
        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(System.Drawing.Point pt);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int WM_HOTKEY = 0x0312;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
            public int X => Left;
            public int Y => Top;
        }
        #endregion

        #region Хоткеи (WinAPI)
        private void RegisterGlobalHotkey(string hotkeyString, string profileId, Action action)
        {
            if (_hotkeySource == null)
            {
                var helper = new WindowInteropHelper(this);
                _hotkeySource = HwndSource.FromHwnd(helper.Handle);
                _hotkeySource.AddHook(HwndHook);
            }

            var (modifiers, vk) = ParseHotkey(hotkeyString);
            if (vk == 0) return;

            int id = _hotkeyIdCounter++;
            if (RegisterHotKey(_hotkeySource.Handle, id, modifiers, vk))
            {
                _hotkeyActions[id.ToString()] = action;
            }
        }

        private void UnregisterAllHotkeys()
        {
            if (_hotkeySource != null)
            {
                foreach (var id in _hotkeyActions.Keys.ToList())
                {
                    int idInt = int.Parse(id);
                    UnregisterHotKey(_hotkeySource.Handle, idInt);
                }
                _hotkeyActions.Clear();
                _hotkeyIdCounter = 1;
            }
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                string id = wParam.ToInt32().ToString();
                if (_hotkeyActions.TryGetValue(id, out var action))
                {
                    action();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private (uint Modifiers, uint Vk) ParseHotkey(string hotkey)
        {
            var parts = hotkey.Split(new char[] { '+', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            uint modifiers = 0;
            uint vk = 0;

            foreach (var part in parts)
            {
                var p = part.Trim().ToLowerInvariant();
                switch (p)
                {
                    case "ctrl": modifiers |= 0x0002; break;
                    case "alt": modifiers |= 0x0001; break;
                    case "shift": modifiers |= 0x0004; break;
                    case "win": modifiers |= 0x0008; break;
                    default:
                        if (p.Length == 1 && char.IsDigit(p[0]))
                        {
                            vk = (uint)KeyInterop.VirtualKeyFromKey((Key)(Key.D0 + (p[0] - '0')));
                        }
                        else if (Enum.TryParse<Key>(p, true, out var key))
                        {
                            vk = (uint)KeyInterop.VirtualKeyFromKey(key);
                        }
                        break;
                }
            }

            return (modifiers, vk);
        }
        #endregion

        #region Модели
        public class WindowDefinition : INotifyPropertyChanged
        {
            public string Id { get; set; } = Guid.NewGuid().ToString();
            public string ProcessName { get; set; } = "";
            public string WindowTitle { get; set; } = "";
            public string WindowClass { get; set; } = "";
            public string ExecutablePath { get; set; } = "";
            public event PropertyChangedEventHandler PropertyChanged;
        }

        public class WindowPlacement
        {
            public string WindowDefinitionId { get; set; } = "";
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
        }

        public class WindowProfile : INotifyPropertyChanged
        {
            public string Id { get; set; } = Guid.NewGuid().ToString();
            private string _name = "Новый профиль";
            private string _hotkey = "Ctrl+Alt+1";

            public string Name { get => _name; set { _name = value; OnPropertyChanged(); } }
            public string Hotkey { get => _hotkey; set { _hotkey = value; OnPropertyChanged(); } }
            public List<WindowPlacement> Windows { get; set; } = new();
            public event PropertyChangedEventHandler PropertyChanged;
            protected void OnPropertyChanged([CallerMemberName] string name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public class AppSettings
        {
            public List<WindowDefinition> KnownWindows { get; set; } = new();
            public List<WindowProfile> Profiles { get; set; } = new();
        }
        #endregion

        #region Управление окнами
        private WindowInfo GetWindowInfo(IntPtr hWnd)
        {
            try
            {
                var title = new StringBuilder(256);
                GetWindowText(hWnd, title, 256);
                var className = new StringBuilder(256);
                GetClassName(hWnd, className, 256);
                var processId = 0u;
                GetWindowThreadProcessId(hWnd, out processId);
                var process = Process.GetProcessById((int)processId);
                return new WindowInfo
                {
                    Handle = hWnd,
                    Title = title.ToString(),
                    ClassName = className.ToString(),
                    ProcessName = process.ProcessName,
                    ExecutablePath = process.MainModule?.FileName ?? ""
                };
            }
            catch { return null; }
        }

        private void ApplyPlacement(IntPtr hWnd, WindowPlacement placement)
        {
            const int SW_RESTORE = 9;
            ShowWindow(hWnd, SW_RESTORE);
            MoveWindow(hWnd, placement.X, placement.Y, placement.Width, placement.Height, true);
            SetForegroundWindow(hWnd);
        }

        private (int X, int Y, int Width, int Height) GetActualPlacement(IntPtr hWnd)
        {
            return GetWindowRect(hWnd, out RECT rect) ? (rect.X, rect.Y, rect.Width, rect.Height) : (0, 0, 800, 600);
        }
        #endregion

        #region Выбор окон мышью
        private void StartWindowSelection()
        {
            _selectedWindows.Clear();
            _isSelecting = true;

            var msg = new MessageBoxWindow("Выберите окна кликом. Нажмите Esc для завершения.");
            msg.Owner = this;
            msg.ShowDialog();

            _hook = Hook.GlobalEvents();
            _hook.MouseDownExt += OnMouseDownExt;
            _hook.MouseMoveExt += OnMouseMoveExt;
            _hook.KeyDownExt += OnKeyDownExt;

            _selectionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _selectionTimer.Tick += (s, e) => UpdateHighlight();
            _selectionTimer.Start();
        }

        private void OnMouseMoveExt(object sender, MouseEventArgs e)
        {
            if (!_isSelecting) return;
            var pt = new System.Drawing.Point(e.X, e.Y);
            var hWnd = WindowFromPoint(pt);
            if (hWnd != IntPtr.Zero && hWnd != _currentWindowUnderCursor)
            {
                _currentWindowUnderCursor = hWnd;
            }
        }

        private void UpdateHighlight()
        {
            if (!_isSelecting || _currentWindowUnderCursor == IntPtr.Zero) return;

            _highlightWindow?.Close();
            _highlightWindow = null;

            if (GetWindowRect(_currentWindowUnderCursor, out RECT rect))
            {
                _highlightWindow = new Window
                {
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Width = rect.Width,
                    Height = rect.Height,
                    Left = rect.Left,
                    Top = rect.Top,
                    Content = new Border
                    {
                        BorderBrush = Brushes.Red,
                        BorderThickness = new Thickness(2),
                        Background = Brushes.Transparent
                    }
                };
                _highlightWindow.Show();
            }
        }

        private void OnMouseDownExt(object sender, MouseEventArgs e)
        {
            if (!_isSelecting || e.Button != MouseButtons.Left) return;

            var pt = new System.Drawing.Point(e.X, e.Y);
            var hWnd = WindowFromPoint(pt);
            if (hWnd != IntPtr.Zero)
            {
                var info = GetWindowInfo(hWnd);
                if (info != null && !_selectedWindows.Any(w => w.Handle == hWnd))
                {
                    _selectedWindows.Add(info);
                    System.Media.SystemSounds.Beep.Play();
                }
            }
            e.Handled = true;
        }

        private void OnKeyDownExt(object sender, KeyEventArgs e)
        {
            if (!_isSelecting) return;
            if (e.Key == Key.Escape)
            {
                FinishSelection();
            }
        }

        private void FinishSelection()
        {
            _isSelecting = false;
            _selectionTimer?.Stop();
            _hook?.Dispose();
            _highlightWindow?.Close();

            if (_selectedWindows.Count == 0)
            {
                MessageBox.Show("Окна не выбраны.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var dialog = new ProfileCreationDialog();
            if (dialog.ShowDialog() == true)
            {
                var name = dialog.ProfileName;
                var hotkey = dialog.Hotkey;

                var profile = new WindowProfile { Name = name, Hotkey = hotkey };

                foreach (var win in _selectedWindows)
                {
                    var existing = _settings.KnownWindows.FirstOrDefault(d =>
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
                        _settings.KnownWindows.Add(existing);
                    }

                    var placement = GetActualPlacement(win.Handle);
                    profile.Windows.Add(new WindowPlacement
                    {
                        WindowDefinitionId = existing.Id,
                        X = placement.X,
                        Y = placement.Y,
                        Width = placement.Width,
                        Height = placement.Height
                    });
                }

                _settings.Profiles.Add(profile);
                SaveSettings();
                MessageBox.Show($"Профиль «{name}» сохранён!\nВыбрано окон: {_selectedWindows.Count}", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        #endregion

        #region Диалоги
        public class MessageBoxWindow : Window
        {
            public MessageBoxWindow(string message)
            {
                this.Title = "Информация";
                this.Width = 400;
                this.Height = 150;
                this.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                this.ResizeMode = ResizeMode.NoResize;
                this.Content = new StackPanel
                {
                    Margin = new Thickness(20),
                    Children =
                    {
                        new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                        new Button { Content = "OK", Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right }
                    }
                };
                ((Button)this.Content.Children[1]).Click += (s, e) => this.DialogResult = true;
            }
        }

        public class ProfileCreationDialog : Window
        {
            public string ProfileName { get; private set; } = "";
            public string Hotkey { get; private set; } = "";

            public ProfileCreationDialog()
            {
                this.Title = "Создание профиля";
                this.Width = 350;
                this.Height = 200;
                this.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                this.ResizeMode = ResizeMode.NoResize;

                var grid = new Grid();
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var nameLabel = new Label { Content = "Название профиля:", Margin = new Thickness(10) };
                var nameBox = new TextBox { Margin = new Thickness(10), Name = "NameBox" };

                var hotkeyLabel = new Label { Content = "Хоткей (Ctrl+Alt+1):", Margin = new Thickness(10) };
                var hotkeyBox = new TextBox { Margin = new Thickness(10), Text = "Ctrl+Alt+1", Name = "HotkeyBox" };

                var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var okButton = new Button { Content = "Создать", Margin = new Thickness(5), Width = 80 };
                var cancelButton = new Button { Content = "Отмена", Margin = new Thickness(5, 5, 15, 5), Width = 80 };

                okButton.Click += (s, e) =>
                {
                    ProfileName = nameBox.Text;
                    Hotkey = hotkeyBox.Text;
                    this.DialogResult = true;
                };
                cancelButton.Click += (s, e) => this.DialogResult = false;

                buttonPanel.Children.Add(okButton);
                buttonPanel.Children.Add(cancelButton);

                grid.Children.Add(nameLabel); Grid.SetRow(nameLabel, 0);
                grid.Children.Add(nameBox); Grid.SetRow(nameBox, 1);
                grid.Children.Add(hotkeyLabel); Grid.SetRow(hotkeyLabel, 2);
                grid.Children.Add(hotkeyBox); Grid.SetRow(hotkeyBox, 3);
                grid.Children.Add(buttonPanel); Grid.SetRow(buttonPanel, 4);

                this.Content = grid;
            }
        }
        #endregion

        #region Загрузка / Сохранение
        private void LoadSettings()
        {
            if (File.Exists(ConfigFile))
            {
                try
                {
                    var json = File.ReadAllText(ConfigFile);
                    _settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new();
                }
                catch { _settings = new(); }
            }
            RegisterAllHotkeys();
        }

        private void SaveSettings()
        {
            var json = JsonConvert.SerializeObject(_settings, Formatting.Indented);
            File.WriteAllText(ConfigFile, json);
            RegisterAllHotkeys();
        }

        private void RegisterAllHotkeys()
        {
            UnregisterAllHotkeys();
            foreach (var profile in _settings.Profiles)
            {
                var p = profile;
                RegisterGlobalHotkey(p.Hotkey, p.Id, () => ApplyProfile(p));
            }
        }

        private void ApplyProfile(WindowProfile profile)
        {
            foreach (var wp in profile.Windows)
            {
                var def = _settings.KnownWindows.FirstOrDefault(d => d.Id == wp.WindowDefinitionId);
                if (def != null)
                {
                    var hWnd = FindWindowByDefinition(def);
                    if (hWnd != IntPtr.Zero)
                    {
                        ApplyPlacement(hWnd, wp);
                    }
                }
            }
        }

        private IntPtr FindWindowByDefinition(WindowDefinition def)
        {
            foreach (var win in GetAllWindows())
            {
                if (!string.IsNullOrEmpty(def.ProcessName) && win.ProcessName != def.ProcessName) continue;
                if (!string.IsNullOrEmpty(def.WindowTitle) && !win.Title.Contains(def.WindowTitle, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(def.WindowClass) && win.ClassName != def.WindowClass) continue;
                return win.Handle;
            }
            return IntPtr.Zero;
        }

        private List<WindowInfo> GetAllWindows()
        {
            var windows = new List<WindowInfo>();
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    if (process.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(process.MainWindowTitle))
                    {
                        windows.Add(GetWindowInfo(process.MainWindowHandle));
                    }
                }
                catch { }
            }
            return windows.Where(w => w != null).ToList();
        }
        #endregion

        #region Трей
        private void InitializeTrayIcon()
        {
            _trayIcon = new Hardcodet.Wpf.TaskbarNotification.TaskbarIcon
            {
                IconSource = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/icon.ico")),
                ToolTipText = "Window Layout Manager"
            };

            var menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem("Выбрать и сохранить окна", (s, e) => StartWindowSelection()));
            menu.Items.Add(CreateMenuItem("Управление профилями", (s, e) => MessageBox.Show("Редактор профилей будет добавлен позже.")));
            menu.Items.Add(CreateMenuItem("Выход", (s, e) => Application.Current.Shutdown()));

            _trayIcon.ContextMenu = menu;
            _trayIcon.TrayMouseDoubleClick += (s, e) => StartWindowSelection();
        }

        private MenuItem CreateMenuItem(string header, RoutedEventHandler handler)
        {
            var item = new MenuItem { Header = header };
            item.Click += handler;
            return item;
        }
        #endregion
    }

    public class WindowInfo
    {
        public IntPtr Handle { get; set; }
        public string Title { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string ProcessName { get; set; } = "";
        public string ExecutablePath { get; set; } = "";
    }
}