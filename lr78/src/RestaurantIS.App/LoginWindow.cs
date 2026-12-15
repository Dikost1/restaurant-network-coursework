using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using RestaurantIS.Core;

namespace RestaurantIS.App;

/// <summary>Окно аутентификации пользователя (рисунок 5 методических указаний).</summary>
public sealed class LoginWindow : Window
{
    readonly string _dbPath;
    readonly TextBox _login = new() { Watermark = "имя пользователя", Width = 240 };
    readonly TextBox _password = new() { Watermark = "пароль", PasswordChar = '●', Width = 240 };
    readonly TextBlock _error = new() { Foreground = Ui.ErrorBrush, TextWrapping = TextWrapping.Wrap, MinHeight = 20 };
    readonly Button _ok;
    int _failures;

    /// <summary>Успешно открытый сеанс; null — пользователь отказался от входа.</summary>
    public Session? Session { get; private set; }

    public LoginWindow(string dbPath, string? login = null)
    {
        _dbPath = dbPath;
        Title = "Вход в систему";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _login.Text = login;

        var logo = new Border
        {
            Width = 56, Height = 56, CornerRadius = new CornerRadius(12), Background = Ui.Accent, Margin = new Thickness(0, 0, 14, 0),
            Child = new TextBlock { Text = "СР", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(Ui.Label("Сеть ресторанов", 20, FontWeight.Bold, Brushes.White));
        titles.Children.Add(Ui.Label("Информационная система", 13, FontWeight.Normal, new SolidColorBrush(Color.Parse("#DCE6F2"))));
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(logo);
        header.Children.Add(titles);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), Margin = new Thickness(26, 20, 26, 4) };
        var l1 = new TextBlock { Text = "Пользователь", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 14, 6) };
        var l2 = new TextBlock { Text = "Пароль", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 14, 6) };
        Grid.SetRow(l2, 1);
        Grid.SetColumn(_login, 1);
        Grid.SetColumn(_password, 1);
        Grid.SetRow(_password, 1);
        _login.Margin = _password.Margin = new Thickness(0, 6);
        grid.Children.Add(l1);
        grid.Children.Add(_login);
        grid.Children.Add(l2);
        grid.Children.Add(_password);

        _ok = new Button { Content = "Войти", IsDefault = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        _ok.Classes.Add("accent");
        _ok.Click += (_, _) => TryLogin();
        var cancel = new Button { Content = "Отмена", IsCancel = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        buttons.Children.Add(_ok);
        buttons.Children.Add(cancel);

        var bottom = new StackPanel { Margin = new Thickness(26, 0, 26, 20), Spacing = 8 };
        bottom.Children.Add(_error);
        bottom.Children.Add(buttons);
        bottom.Children.Add(Ui.Label($"База данных: {Path.GetFileName(dbPath)}", 11, FontWeight.Normal, Ui.Muted));

        var root = new StackPanel();
        root.Children.Add(new Border { Background = Ui.Accent, Padding = new Thickness(26, 18), Child = header });
        root.Children.Add(grid);
        root.Children.Add(bottom);
        Content = root;

        Opened += (_, _) => (string.IsNullOrEmpty(_login.Text) ? _login : _password).Focus();
    }

    /// <summary>Заполнить поля (используется при подготовке снимков экрана).</summary>
    public void Fill(string login, string password) { _login.Text = login; _password.Text = password; }

    public void TryLogin()
    {
        try
        {
            Session = Core.Session.LogIn(_dbPath, _login.Text ?? "", _password.Text ?? "");
            Close();
        }
        catch (UnauthorizedAccessException ex)
        {
            _failures++;
            _error.Text = ex.Message + (_failures >= 3 ? "" : $" Попытка {_failures} из 3.");
            _password.Text = "";
            _password.Focus();
            if (_failures >= 3) Lock();
        }
        catch (Exception ex)
        {
            _error.Text = "Ошибка подключения к базе данных: " + Db.FriendlyError(ex);
        }
    }

    /// <summary>После трёх неудачных попыток вход блокируется на 30 секунд.</summary>
    void Lock()
    {
        _ok.IsEnabled = false;
        int left = 30;
        _error.Text = $"Три неудачные попытки входа. Повторите через {left} с.";
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            left--;
            _error.Text = left > 0 ? $"Три неудачные попытки входа. Повторите через {left} с." : "";
            if (left > 0) return;
            timer.Stop();
            _failures = 0;
            _ok.IsEnabled = true;
        };
        timer.Start();
    }
}
