using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RestaurantIS.Core;

namespace RestaurantIS.App;

/// <summary>
/// Главное окно. Меню строится по таблице app_menu с учётом прав пользователя (app_user_right):
/// пункт показывается, только если у пользователя есть право R на него или на вложенный пункт.
/// </summary>
public sealed class MainWindow : Window
{
    readonly Session _session;
    public Menu MainMenu { get; }
    public event Action? LogoutRequested;
    public bool LoggingOut { get; private set; }

    public MainWindow(Session session)
    {
        _session = session;
        Title = $"Сеть ресторанов — {session.User.FullName} ({session.User.Login})";
        Width = 1180;
        Height = 720;
        MinWidth = 800;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        MainMenu = BuildMenu();

        var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        status.Children.Add(new TextBlock { Text = $"Пользователь: {session.User.FullName} ({session.User.Login})" });
        status.Children.Add(new TextBlock { Text = $"Должность: {session.User.Position ?? "—"}" });
        status.Children.Add(new TextBlock { Text = session.User.IsAdmin ? "Администратор: все права" : $"Доступно функций: {session.Menu.Count(m => !m.HasChildren && m.Dll != "APP" && session.RightsFor(m.Id).R)}" });
        status.Children.Add(new TextBlock { Text = $"База: {Path.GetFileName(session.Db.Path)}" });
        status.Children.Add(new TextBlock { Text = $"Вход: {session.StartedAt:dd.MM.yyyy HH:mm}" });

        var root = new DockPanel();
        DockPanel.SetDock(MainMenu, Dock.Top);
        var sb = Ui.StatusBar(status);
        DockPanel.SetDock(sb, Dock.Bottom);
        root.Children.Add(MainMenu);
        root.Children.Add(sb);
        root.Children.Add(BuildStartPage());
        Content = root;
    }

    Menu BuildMenu()
    {
        var menu = new Menu();
        foreach (var top in _session.Children(0))
        {
            var item = new MenuItem { Header = "_" + top.Name };
            if (top.Dll == "APP")
                item.Click += (_, _) => Run(top);
            else
                foreach (var child in _session.Children(top.Id))
                {
                    var sub = new MenuItem { Header = child.Name };
                    sub.Click += (_, _) => Run(child);
                    item.Items.Add(sub);
                }
            menu.Items.Add(item);
        }
        return menu;
    }

    /// <summary>Стартовая страница: разделы, доступные пользователю, с его правами.</summary>
    Control BuildStartPage()
    {
        var cards = new WrapPanel { Margin = new Thickness(16, 12) };
        foreach (var top in _session.Children(0).Where(t => t.Dll == null))
        {
            var list = new StackPanel { Spacing = 2 };
            list.Children.Add(Ui.Label(top.Name, 16, FontWeight.SemiBold, Ui.Accent));
            list.Children.Add(new Border { Height = 4 });
            foreach (var child in _session.Children(top.Id))
            {
                var link = new Button
                {
                    Content = child.Name, Background = Brushes.Transparent, Padding = new Thickness(2, 2), BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                };
                link.Click += (_, _) => Run(child);
                var rights = new TextBlock { Text = _session.RightsFor(child.Id).ToString(), FontFamily = Ui.Mono, Foreground = Ui.Muted, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                var row = new DockPanel();
                DockPanel.SetDock(rights, Dock.Right);
                row.Children.Add(rights);
                row.Children.Add(link);
                list.Children.Add(row);
            }
            cards.Children.Add(new Border
            {
                Width = 362, Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(14, 12), CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.LightGray, Child = list,
            });
        }
        var page = new StackPanel();
        page.Children.Add(Ui.Header($"Добро пожаловать, {_session.User.FullName}",
            "Выберите раздел в главном меню или на стартовой странице. Справа от пункта указаны ваши права: R — просмотр, W — добавление, E — изменение, D — удаление."));
        page.Children.Add(cards);
        return new ScrollViewer { Content = page };
    }

    /// <summary>Выполнение функции пункта меню: явная загрузка DLL и вызов функции модуля.</summary>
    public void Run(MenuEntry entry)
    {
        if (entry.Dll == "APP")
        {
            if (entry.Function == "Logout") Logout();
            return;
        }
        var rights = _session.RightsFor(entry.Id);
        if (!rights.R)
        {
            _ = Dialogs.Warning(this, "Недостаточно прав для выполнения функции.");
            return;
        }
        try
        {
            var command = ModuleLoader.CreateCommand(entry.Dll!, entry.Function!);
            command.Execute(new ModuleContext { Session = _session, Item = entry, Rights = rights, Owner = this });
        }
        catch (Exception ex)
        {
            _ = Dialogs.Error(this, $"Не удалось выполнить функцию {entry.Dll}.{entry.Function}:\n{Db.FriendlyError(ex.InnerException ?? ex)}");
        }
    }

    public void Logout()
    {
        LoggingOut = true;
        LogoutRequested?.Invoke();
    }
}
