using Avalonia.Controls;

namespace RestaurantIS.Core;

/// <summary>
/// Контракт функции модуля. Головной модуль находит в DLL класс с именем из app_menu.function_name,
/// создаёт его экземпляр и вызывает Execute.
/// </summary>
public interface IModuleCommand
{
    void Execute(ModuleContext ctx);
}

/// <summary>Контекст вызова функции модуля: сеанс, пункт меню, права пользователя на этот пункт, главное окно.</summary>
public sealed class ModuleContext
{
    public required Session Session { get; init; }
    public required MenuEntry Item { get; init; }
    public required Rights Rights { get; init; }
    public required Window Owner { get; init; }

    public Db Db => Session.Db;

    /// <summary>Показать немодальное окно модуля (окно регистрируется и закрывается при выходе пользователя).</summary>
    public void Show(Window w) => WindowHost.Show(w, Owner, Session.Settings);

    /// <summary>Контекст для вложенного окна (например, состава документа) с теми же правами.</summary>
    public ModuleContext With(Rights rights) => new() { Session = Session, Item = Item, Rights = rights, Owner = Owner };
}

/// <summary>Учёт открытых окон и применение пользовательских настроек.</summary>
public static class WindowHost
{
    static readonly List<Window> Opened = new();

    /// <summary>Вызывается после показа каждого окна (используется утилитой снятия снимков экрана).</summary>
    public static Action<Window>? WindowShown { get; set; }

    public static IReadOnlyList<Window> Windows => Opened;

    public static void Show(Window w, Window? owner, UserSettings? settings)
    {
        if (settings != null) Apply(w, settings);
        Opened.Add(w);
        w.Closed += (_, _) => Opened.Remove(w);
        if (owner != null && owner.IsVisible) w.Show(owner); else w.Show();
        WindowShown?.Invoke(w);
    }

    public static void Apply(Window w, UserSettings s) => w.FontSize = s.FontSize;

    public static void ApplyAll(UserSettings s)
    {
        Ui.ApplyTheme(s);
        foreach (var w in Opened.ToList()) Apply(w, s);
    }

    public static void CloseAll()
    {
        foreach (var w in Opened.ToList()) w.Close();
        Opened.Clear();
    }
}

/// <summary>Базовый класс функций, открывающих окно работы с таблицей.</summary>
public abstract class TableCommand : IModuleCommand
{
    protected abstract TableSpec CreateSpec();
    public TableSpec Spec => CreateSpec();
    public void Execute(ModuleContext ctx) => ctx.Show(new TableWindow(ctx, CreateSpec()));
}
