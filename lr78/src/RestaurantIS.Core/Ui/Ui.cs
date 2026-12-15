using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace RestaurantIS.Core;

/// <summary>Общие элементы оформления интерфейса.</summary>
public static class Ui
{
    public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#2F5D8A"));
    public static readonly IBrush AccentLight = new SolidColorBrush(Color.Parse("#E7EEF6"));
    public static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#B3261E"));
    public static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#6B7280"));
    public static readonly FontFamily Mono = new("Menlo, Consolas, Courier New, monospace");

    public static void ApplyTheme(UserSettings s)
    {
        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = s.Theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    public static Button Button(string text, EventHandler<Avalonia.Interactivity.RoutedEventArgs> click, string? tip = null, bool accent = false)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(12, 5), VerticalAlignment = VerticalAlignment.Center };
        if (accent) b.Classes.Add("accent");
        if (tip != null) ToolTip.SetTip(b, tip);
        b.Click += click;
        return b;
    }

    public static TextBlock Label(string text, double size = 0, FontWeight weight = FontWeight.Normal, IBrush? brush = null)
    {
        var t = new TextBlock { Text = text, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        if (size > 0) t.FontSize = size;
        if (brush != null) t.Foreground = brush;
        return t;
    }

    public static Control Separator() => new Border { Width = 1, Margin = new Thickness(4, 2, 10, 2), Background = Brushes.Silver };

    /// <summary>Заголовок окна: полоса с названием и пояснением.</summary>
    public static Control Header(string title, string? subtitle)
    {
        var sp = new StackPanel { Spacing = 2 };
        sp.Children.Add(Label(title, 18, FontWeight.SemiBold, Brushes.White));
        if (!string.IsNullOrEmpty(subtitle)) sp.Children.Add(Label(subtitle, 12, FontWeight.Normal, new SolidColorBrush(Color.Parse("#DCE6F2"))));
        return new Border { Background = Accent, Padding = new Thickness(14, 10), Child = sp };
    }

    public static Border StatusBar(Control content) =>
        new() { Padding = new Thickness(10, 4), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Brushes.LightGray, Child = content };

    public static Window BaseWindow(string title, double width, double height) => new()
    {
        Title = title,
        Width = width,
        Height = height,
        MinWidth = 420,
        MinHeight = 260,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
    };

    public static ScrollViewer Scroll(Control c) => new() { Content = c, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
}

/// <summary>Окна сообщений (информация, ошибка, подтверждение).</summary>
public static class Dialogs
{
    public enum Kind { Info, Warning, Error, Question }

    public static Window Create(string title, string text, Kind kind, bool confirm, Action<bool> done)
    {
        var w = new Window
        {
            Title = title, Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        (string sym, string color) = kind switch
        {
            Kind.Error => ("✕", "#B3261E"),
            Kind.Warning => ("!", "#C77700"),
            Kind.Question => ("?", "#2F5D8A"),
            _ => ("i", "#2F5D8A"),
        };
        var icon = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.Parse(color)),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = sym, Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var msg = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var body = new DockPanel { Margin = new Thickness(18, 18, 18, 10) };
        DockPanel.SetDock(icon, Dock.Left);
        icon.Margin = new Thickness(0, 0, 14, 0);
        body.Children.Add(icon);
        body.Children.Add(msg);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(18, 0, 18, 16), Spacing = 8 };
        bool result = false;
        var ok = new Button { Content = confirm ? "Да" : "ОК", IsDefault = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        ok.Click += (_, _) => { result = true; w.Close(); };
        buttons.Children.Add(ok);
        if (confirm)
        {
            var no = new Button { Content = "Нет", IsCancel = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            no.Click += (_, _) => { result = false; w.Close(); };
            buttons.Children.Add(no);
        }
        var root = new StackPanel();
        root.Children.Add(body);
        root.Children.Add(buttons);
        w.Content = root;
        w.Closed += (_, _) => done(result);
        return w;
    }

    static Task<bool> Show(Window? owner, string title, string text, Kind kind, bool confirm)
    {
        var tcs = new TaskCompletionSource<bool>();
        var w = Create(title, text, kind, confirm, r => tcs.TrySetResult(r));
        if (owner != null && owner.IsVisible) w.ShowDialog(owner); else w.Show();
        WindowHost.WindowShown?.Invoke(w);
        return tcs.Task;
    }

    public static Task Info(Window? owner, string text, string title = "Сообщение") => Show(owner, title, text, Kind.Info, false);
    public static Task Warning(Window? owner, string text, string title = "Внимание") => Show(owner, title, text, Kind.Warning, false);
    public static Task Error(Window? owner, string text, string title = "Ошибка") => Show(owner, title, text, Kind.Error, false);
    public static Task<bool> Confirm(Window? owner, string text, string title = "Подтверждение") => Show(owner, title, text, Kind.Question, true);
}
