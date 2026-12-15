using Avalonia;
using RestaurantIS.Core;

namespace RestaurantIS.App;

/// <summary>Головной модуль (EXE): аутентификация, построение меню, явная загрузка модулей-DLL.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        App.DbPath = DbInitializer.ResolveDbPath(args);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
