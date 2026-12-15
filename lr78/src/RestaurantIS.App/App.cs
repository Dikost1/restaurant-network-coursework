using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using RestaurantIS.Core;

namespace RestaurantIS.App;

public sealed class App : Application
{
    public static string DbPath { get; set; } = "";

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://RestaurantIS/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml"),
        });
        // Числа в таблицах выравниваются по правому краю
        Styles.Add(new Style(x => x.OfType<DataGridCell>().Class("num"))
        {
            Setters = { new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Right) },
        });
        RequestedThemeVariant = ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                DbInitializer.EnsureCreated(DbPath);
                ShowLogin(desktop, null);
            }
            catch (Exception ex)
            {
                var w = Dialogs.Create("Ошибка запуска", $"Не удалось открыть базу данных {DbPath}:\n{ex.Message}", Dialogs.Kind.Error, false, _ => desktop.Shutdown(1));
                w.Show();
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    static void ShowLogin(IClassicDesktopStyleApplicationLifetime desktop, string? login)
    {
        var lw = new LoginWindow(DbPath, login);
        lw.Closed += (_, _) =>
        {
            if (lw.Session is { } s) ShowMain(desktop, s);
            else desktop.Shutdown();
        };
        lw.Show();
    }

    static void ShowMain(IClassicDesktopStyleApplicationLifetime desktop, Session session)
    {
        Ui.ApplyTheme(session.Settings);
        var mw = new MainWindow(session);
        // «Выход»: закрыть окна пользователя, завершить сеанс и вернуться к окну аутентификации
        mw.LogoutRequested += () =>
        {
            WindowHost.CloseAll();
            mw.Close();
            session.Dispose();
            Ui.ApplyTheme(new UserSettings());
            ShowLogin(desktop, session.User.Login);
        };
        mw.Closed += (_, _) =>
        {
            if (mw.LoggingOut) return;
            WindowHost.CloseAll();
            session.Dispose();
            desktop.Shutdown();
        };
        WindowHost.Apply(mw, session.Settings);
        mw.Show();
    }
}
