// Модуль MISC.dll — пункт меню «Разное»: настройка, смена пароля, пользователи и права.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using RestaurantIS.Core;

namespace RestaurantIS.Modules.Misc;

/// <summary>Настройка интерфейса: размер шрифта, тема, вид таблиц. Настройки сохраняются для пользователя.</summary>
public sealed class Settings : IModuleCommand
{
    public void Execute(ModuleContext ctx)
    {
        var w = Create(ctx.Session);
        WindowHost.Apply(w, ctx.Session.Settings);
        w.ShowDialog(ctx.Owner);
        WindowHost.WindowShown?.Invoke(w);
    }

    public static Window Create(Session session)
    {
        var s = session.Settings;
        var w = new Window
        {
            Title = "Настройка", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        var preview = new TextBlock { Text = "Пример текста: Ресторан «Сибирская кухня»", FontSize = s.FontSize, Margin = new Thickness(0, 4, 0, 0) };
        var fontValue = new TextBlock { Text = $"{s.FontSize:0} pt", Width = 50, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = 10, Maximum = 22, Value = s.FontSize, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 280 };
        slider.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBaseValue) return;
            preview.FontSize = slider.Value;
            fontValue.Text = $"{slider.Value:0} pt";
        };
        var light = new RadioButton { Content = "Светлая", GroupName = "theme", IsChecked = s.Theme != "Dark", Margin = new Thickness(0, 0, 16, 0) };
        var dark = new RadioButton { Content = "Тёмная", GroupName = "theme", IsChecked = s.Theme == "Dark" };
        var compact = new CheckBox { Content = "Компактные строки таблиц", IsChecked = s.CompactGrid };
        var confirm = new CheckBox { Content = "Запрашивать подтверждение при удалении записей", IsChecked = s.ConfirmDelete };

        var body = new StackPanel { Margin = new Thickness(20, 14), Spacing = 10 };
        body.Children.Add(Ui.Label("Размер шрифта", 0, FontWeight.SemiBold));
        var fontRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        fontRow.Children.Add(slider);
        fontRow.Children.Add(fontValue);
        body.Children.Add(fontRow);
        body.Children.Add(preview);
        body.Children.Add(Ui.Label("Тема оформления", 0, FontWeight.SemiBold));
        var themeRow = new StackPanel { Orientation = Orientation.Horizontal };
        themeRow.Children.Add(light);
        themeRow.Children.Add(dark);
        body.Children.Add(themeRow);
        body.Children.Add(Ui.Label("Таблицы", 0, FontWeight.SemiBold));
        body.Children.Add(compact);
        body.Children.Add(confirm);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(20, 4, 20, 16) };
        var defaults = new Button { Content = "По умолчанию" };
        defaults.Click += (_, _) => { slider.Value = 14; light.IsChecked = true; compact.IsChecked = false; confirm.IsChecked = true; };
        var save = new Button { Content = "Сохранить", IsDefault = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        save.Classes.Add("accent");
        save.Click += async (_, _) =>
        {
            s.FontSize = slider.Value;
            s.Theme = dark.IsChecked == true ? "Dark" : "Light";
            s.CompactGrid = compact.IsChecked == true;
            s.ConfirmDelete = confirm.IsChecked == true;
            try
            {
                s.Save(session.Db, session.User.Id);
                WindowHost.ApplyAll(s);
                w.Close();
            }
            catch (Exception ex) { await Dialogs.Error(w, "Не удалось сохранить настройки: " + Db.FriendlyError(ex)); }
        };
        var cancel = new Button { Content = "Отмена", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => w.Close();
        buttons.Children.Add(defaults);
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);

        var root = new StackPanel();
        root.Children.Add(Ui.Header("Настройка", $"Параметры интерфейса пользователя {session.User.Login}"));
        root.Children.Add(body);
        root.Children.Add(buttons);
        w.Content = root;
        return w;
    }

    static readonly AvaloniaProperty RangeBaseValue = Avalonia.Controls.Primitives.RangeBase.ValueProperty;
}

/// <summary>Смена пароля текущего пользователя (рисунок 6 методических указаний).</summary>
public sealed class ChangePassword : IModuleCommand
{
    public void Execute(ModuleContext ctx)
    {
        var w = Create(ctx.Session);
        WindowHost.Apply(w, ctx.Session.Settings);
        w.ShowDialog(ctx.Owner);
        WindowHost.WindowShown?.Invoke(w);
    }

    public static Window Create(Session session, string? oldPwd = null, string? newPwd = null, string? confirmPwd = null)
    {
        var w = new Window
        {
            Title = "Смена пароля", Width = 440, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        TextBox Pwd(string? text) => new() { PasswordChar = '●', Text = text, Width = 230 };
        var login = new TextBox { Text = session.User.Login, IsReadOnly = true, Width = 230 };
        var oldBox = Pwd(oldPwd);
        var newBox = Pwd(newPwd);
        var confirmBox = Pwd(confirmPwd);
        var error = new TextBlock { Foreground = Ui.ErrorBrush, TextWrapping = TextWrapping.Wrap };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), Margin = new Thickness(20, 16, 20, 6) };
        void Row(int r, string label, Control c)
        {
            var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 14, 5) };
            Grid.SetRow(l, r);
            Grid.SetRow(c, r);
            Grid.SetColumn(c, 1);
            c.Margin = new Thickness(0, 5);
            grid.Children.Add(l);
            grid.Children.Add(c);
        }
        Row(0, "Пользователь", login);
        Row(1, "Текущий пароль", oldBox);
        Row(2, "Новый пароль", newBox);
        Row(3, "Подтверждение", confirmBox);

        var hint = new TextBlock
        {
            Text = "Новый пароль: не менее 8 символов, буквы и цифры, не содержит логин и отличается от текущего.",
            Foreground = Ui.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap,
        };
        var ok = new Button { Content = "Сменить пароль", IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        ok.Click += async (_, _) =>
        {
            try
            {
                session.ChangePassword(oldBox.Text ?? "", newBox.Text ?? "", confirmBox.Text ?? "");
                w.Close();
                await Dialogs.Info(null, "Пароль успешно изменён. Используйте новый пароль при следующем входе в систему.", "Смена пароля");
            }
            catch (InvalidOperationException ex) { error.Text = ex.Message; }
            catch (Exception ex) { error.Text = "Ошибка: " + Db.FriendlyError(ex); }
        };
        var cancel = new Button { Content = "Отмена", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => w.Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var bottom = new StackPanel { Margin = new Thickness(20, 0, 20, 16), Spacing = 6 };
        bottom.Children.Add(hint);
        bottom.Children.Add(error);
        bottom.Children.Add(buttons);

        var root = new StackPanel();
        root.Children.Add(Ui.Header("Смена пароля", session.User.FullName));
        root.Children.Add(grid);
        root.Children.Add(bottom);
        w.Content = root;
        w.Tag = (Action)(() => ok.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)));
        return w;
    }
}

/// <summary>Администрирование: пользователи системы и их права на пункты меню (таблицы app_user, app_user_right).</summary>
public sealed class Users : IModuleCommand
{
    public void Execute(ModuleContext ctx) => ctx.Show(new UsersWindow(ctx));
}

public sealed class UsersWindow : Window
{
    readonly ModuleContext _ctx;
    readonly ResultGrid _grid = new();
    readonly TextBlock _status = new();

    static readonly TableSpec UserSpec = new()
    {
        Table = "app_user", Key = "user_id", Title = "Пользователи",
        Columns =
        {
            Col.Text("login", "Логин", max: 32, pattern: @"^[A-Za-z0-9_.]{3,32}$", hint: "латинские буквы, цифры, «_» и «.», от 3 до 32 символов", def: "user"),
            Col.Text("full_name", "ФИО", max: 120),
            Col.Text("position", "Должность", req: false, max: 120),
            new ColumnSpec { Name = "is_admin", Header = "Администратор (все права)", Type = ColType.Bool, Default = _ => 0L },
            new ColumnSpec { Name = "password", Header = "Пароль", IsPassword = true, Required = true, Check = v => PasswordHasher.CheckStrength(v?.ToString() ?? "")?.TrimEnd('.').ToLowerInvariant() },
        },
        // Те же требования, что и при смене пароля: пароль не должен содержать логин
        RowCheck = v => v["login"] is string l && v["password"] is string p ? PasswordHasher.CheckStrength(p, l) : null,
    };

    /// <summary>Есть ли уже пользователь с таким логином (без учёта регистра, как в ограничении COLLATE NOCASE).</summary>
    bool LoginExists(object? login) =>
        Convert.ToInt64(_ctx.Db.Scalar("SELECT count(*) FROM app_user WHERE login = @l COLLATE NOCASE",
            new Dictionary<string, object?> { ["l"] = login })) > 0;

    async Task<bool> Allowed(bool right, string action)
    {
        if (right) return true;
        await Dialogs.Warning(this, $"Недостаточно прав: {action}.");
        return false;
    }

    public UsersWindow(ModuleContext ctx)
    {
        _ctx = ctx;
        Title = "Пользователи и права";
        Width = 1120;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _grid.SetColumns(new[] { ("№", true), ("Логин", false), ("ФИО", false), ("Должность", false), ("Администратор", false), ("Пароль изменён", false), ("Пунктов меню с правами", true) });
        _grid.RowActivated += _ => OpenRights();

        var tools = new WrapPanel { Margin = new Thickness(10, 8) };
        tools.Children.Add(Ui.Button("Добавить пользователя", (_, _) => AddUser(), "Зарегистрировать нового пользователя (логин, ФИО, пароль)", accent: true));
        tools.Children.Add(Ui.Button("Изменить", (_, _) => EditUser()));
        tools.Children.Add(Ui.Button("Назначить пароль", (_, _) => ResetPassword()));
        tools.Children.Add(Ui.Button("Удалить", (_, _) => DeleteUser()));
        tools.Children.Add(Ui.Separator());
        tools.Children.Add(Ui.Button("Права доступа…", (_, _) => OpenRights(), "Права пользователя на пункты меню (R, W, E, D)"));

        var top = new StackPanel();
        top.Children.Add(Ui.Header("Пользователи и права", "Учётные записи хранятся в таблице app_user, права на пункты меню — в app_user_right"));
        top.Children.Add(tools);
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        var sb = Ui.StatusBar(_status);
        DockPanel.SetDock(sb, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(sb);
        root.Children.Add(_grid);
        Content = root;
        Reload();
    }

    public ResultGrid Grid => _grid;

    void Reload()
    {
        var r = _ctx.Db.Query(@"SELECT u.user_id, u.login, u.full_name, coalesce(u.position, ''),
                                       CASE u.is_admin WHEN 1 THEN 'да' ELSE 'нет' END, coalesce(u.password_changed_at, '—'),
                                       (SELECT count(*) FROM app_user_right ur WHERE ur.user_id = u.user_id AND ur.r = 1)
                                FROM app_user u ORDER BY u.user_id");
        _grid.SetRows(ResultGrid.FromQuery(r));
        _status.Text = $"Пользователей: {r.Rows.Count}. Пароли хранятся в виде хеша PBKDF2-SHA256 с солью.";
    }

    public async void AddUser()
    {
        if (!await Allowed(_ctx.Rights.W, "добавление пользователей")) return;
        var spec = UserSpec;
        var values = spec.Columns.ToDictionary(c => c.Name, c => c.Default?.Invoke(_ctx.Db));
        var w = new EditWindow(_ctx.Db, spec, EditMode.Add, values, v =>
        {
            if (LoginExists(v["login"])) return $"Пользователь с логином «{v["login"]}» уже существует. Выберите другой логин.";
            if (Convert.ToInt64(v["is_admin"]) == 1 && !_ctx.Session.User.IsAdmin) return "Назначить администратора может только администратор.";
            _ctx.Db.Execute("INSERT INTO app_user (login, password_hash, full_name, position, is_admin) VALUES (@l, @h, @n, @p, @a)",
                new Dictionary<string, object?> { ["l"] = v["login"], ["h"] = PasswordHasher.Hash((string)v["password"]!), ["n"] = v["full_name"], ["p"] = v["position"], ["a"] = v["is_admin"] });
            // Новому пользователю по умолчанию доступны настройка, смена пароля и справка
            long id = _ctx.Db.LastInsertId;
            _ctx.Db.Execute("INSERT INTO app_user_right (user_id, menu_id, r) SELECT @u, menu_id, 1 FROM app_menu WHERE function_name IN ('Settings','ChangePassword','Contents','About')",
                new Dictionary<string, object?> { ["u"] = id });
            return null;
        });
        await w.ShowDialog(this);
        if (w.Saved) Reload();
    }

    async void EditUser()
    {
        if (_grid.Selected is not { } row) return;
        if (!await Allowed(_ctx.Rights.E, "изменение пользователей")) return;
        var spec = new TableSpec { Table = "app_user", Key = "user_id", Title = "Пользователи", Columns = UserSpec.Columns.Where(c => c.Name is not ("password" or "login")).ToList() };
        var current = _ctx.Db.Query("SELECT full_name, position, is_admin FROM app_user WHERE user_id = @u", new Dictionary<string, object?> { ["u"] = row.Raw[0] }).Rows[0];
        var values = new Dictionary<string, object?> { ["full_name"] = current[0], ["position"] = current[1], ["is_admin"] = current[2] };
        var w = new EditWindow(_ctx.Db, spec, EditMode.Edit, values, v =>
        {
            if (Equals(row.Raw[0], (long)_ctx.Session.User.Id) && Convert.ToInt64(v["is_admin"]) == 0)
                return "Нельзя снять права администратора с самого себя.";
            if (!_ctx.Session.User.IsAdmin && Convert.ToInt64(v["is_admin"]) != Convert.ToInt64(current[2]))
                return "Изменить признак администратора может только администратор.";
            _ctx.Db.Execute("UPDATE app_user SET full_name = @n, position = @p, is_admin = @a WHERE user_id = @u",
                new Dictionary<string, object?> { ["n"] = v["full_name"], ["p"] = v["position"], ["a"] = v["is_admin"], ["u"] = row.Raw[0] });
            return null;
        });
        await w.ShowDialog(this);
        if (w.Saved) Reload();
    }

    async void ResetPassword()
    {
        if (_grid.Selected is not { } row) return;
        if (!await Allowed(_ctx.Rights.E, "назначение паролей")) return;
        string login = row.Text[1];
        var spec = new TableSpec
        {
            Table = "app_user", Key = "user_id", Title = $"Пароль пользователя {login}", Columns = { UserSpec.Column("password") },
            RowCheck = v => v["password"] is string p ? PasswordHasher.CheckStrength(p, login) : null,
        };
        var w = new EditWindow(_ctx.Db, spec, EditMode.Edit, new Dictionary<string, object?>(), v =>
        {
            _ctx.Db.Execute("UPDATE app_user SET password_hash = @h, password_changed_at = datetime('now','localtime') WHERE user_id = @u",
                new Dictionary<string, object?> { ["h"] = PasswordHasher.Hash((string)v["password"]!), ["u"] = row.Raw[0] });
            return null;
        });
        await w.ShowDialog(this);
        if (w.Saved) Reload();
    }

    async void DeleteUser()
    {
        if (_grid.Selected is not { } row) return;
        if (!await Allowed(_ctx.Rights.D, "удаление пользователей")) return;
        if (Equals(row.Raw[0], (long)_ctx.Session.User.Id)) { await Dialogs.Warning(this, "Нельзя удалить учётную запись, под которой выполнен вход."); return; }
        if (!await Dialogs.Confirm(this, $"Удалить пользователя «{row.Text[1]}» и все его права?")) return;
        try
        {
            _ctx.Db.Execute("DELETE FROM app_user WHERE user_id = @u", new Dictionary<string, object?> { ["u"] = row.Raw[0] });
        }
        catch (Exception ex) { await Dialogs.Error(this, "Пользователь не удалён: " + Db.FriendlyError(ex)); }
        Reload();
    }

    public RightsWindow? OpenRights()
    {
        if (_grid.Selected is not { } row) return null;
        var w = new RightsWindow(_ctx, Convert.ToInt32(row.Raw[0]), row.Text[1], row.Text[4] == "да");
        w.Closed += (_, _) => Reload();
        _ctx.Show(w);
        return w;
    }
}

/// <summary>Строка таблицы прав: пункт меню и флажки R, W, E, D.</summary>
public sealed class RightRow
{
    public int MenuId { get; init; }
    public string Section { get; init; } = "";
    public string Item { get; init; } = "";
    public string Module { get; init; } = "";
    public bool R { get; set; }
    public bool W { get; set; }
    public bool E { get; set; }
    public bool D { get; set; }
}

public sealed class RightsWindow : Window
{
    readonly ModuleContext _ctx;
    readonly int _userId;
    readonly List<RightRow> _rows;
    readonly DataGrid _grid;

    public RightsWindow(ModuleContext ctx, int userId, string login, bool isAdmin)
    {
        _ctx = ctx;
        _userId = userId;
        Title = $"Права пользователя {login}";
        Width = 1000;
        Height = 680;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _rows = ctx.Db.Query(@"SELECT m.menu_id, p.item_name, m.item_name, m.dll_name || '.' || m.function_name,
                                      coalesce(r.r, 0), coalesce(r.w, 0), coalesce(r.e, 0), coalesce(r.d, 0)
                               FROM app_menu m
                               JOIN app_menu p ON p.menu_id = m.parent_id
                               LEFT JOIN app_user_right r ON r.menu_id = m.menu_id AND r.user_id = @u
                               WHERE m.dll_name IS NOT NULL AND m.dll_name <> 'APP'
                               ORDER BY p.sort_order, m.sort_order", new Dictionary<string, object?> { ["u"] = userId })
            .Rows.Select(r => new RightRow
            {
                MenuId = Convert.ToInt32(r[0]), Section = (string)r[1]!, Item = (string)r[2]!, Module = (string)r[3]!,
                R = Convert.ToInt64(r[4]) == 1, W = Convert.ToInt64(r[5]) == 1, E = Convert.ToInt64(r[6]) == 1, D = Convert.ToInt64(r[7]) == 1,
            }).ToList();

        _grid = new DataGrid { AutoGenerateColumns = false, ItemsSource = _rows, GridLinesVisibility = DataGridGridLinesVisibility.All, CanUserSortColumns = false, RowHeight = 28 };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Раздел меню", Binding = new Binding(nameof(RightRow.Section)), IsReadOnly = true, Width = new DataGridLength(140) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Пункт меню", Binding = new Binding(nameof(RightRow.Item)), IsReadOnly = true, Width = new DataGridLength(270) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "DLL.Функция", Binding = new Binding(nameof(RightRow.Module)), IsReadOnly = true, Width = new DataGridLength(200) });
        foreach (var (p, h) in new[] { ("R", "R (чтение)"), ("W", "W (запись)"), ("E", "E (изменение)"), ("D", "D (удаление)") })
            _grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = h,
                Width = new DataGridLength(92),
                CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RightRow>((_, _) => new CheckBox
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    [!ToggleButton.IsCheckedProperty] = new Binding(p) { Mode = BindingMode.TwoWay },
                }),
            });

        var tools = new WrapPanel { Margin = new Thickness(10, 8) };
        tools.Children.Add(Ui.Button("Сохранить", (_, _) => Save(), accent: true));
        tools.Children.Add(Ui.Button("Все права", (_, _) => SetAll(true, true)));
        tools.Children.Add(Ui.Button("Только чтение", (_, _) => SetAll(true, false)));
        tools.Children.Add(Ui.Button("Снять все", (_, _) => SetAll(false, false)));
        tools.Children.Add(Ui.Button("Закрыть", (_, _) => Close()));

        var top = new StackPanel();
        top.Children.Add(Ui.Header($"Права пользователя {login}",
            isAdmin ? "Пользователь — администратор: имеет все права независимо от таблицы" : "R — просмотр, W — добавление, E — изменение, D — удаление"));
        top.Children.Add(tools);
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(_grid);
        Content = root;
    }

    void SetAll(bool read, bool write)
    {
        foreach (var r in _rows) { r.R = read; r.W = r.E = r.D = write; }
        _grid.ItemsSource = null;
        _grid.ItemsSource = _rows;
    }

    async void Save()
    {
        if (!_ctx.Rights.E) { await Dialogs.Warning(this, "Недостаточно прав для изменения прав пользователей."); return; }
        try
        {
            using var tx = _ctx.Db.BeginTransaction();
            _ctx.Db.Execute("DELETE FROM app_user_right WHERE user_id = @u", new Dictionary<string, object?> { ["u"] = _userId });
            foreach (var r in _rows.Where(r => r.R || r.W || r.E || r.D))
            {
                // Права на изменение без права чтения не имеют смысла: R устанавливается автоматически
                _ctx.Db.Execute("INSERT INTO app_user_right (user_id, menu_id, r, w, e, d) VALUES (@u, @m, 1, @w, @e, @d)",
                    new Dictionary<string, object?> { ["u"] = _userId, ["m"] = r.MenuId, ["w"] = r.W ? 1 : 0, ["e"] = r.E ? 1 : 0, ["d"] = r.D ? 1 : 0 });
            }
            tx.Commit();
            await Dialogs.Info(this, "Права сохранены. Изменения вступят в силу при следующем входе пользователя в систему.");
        }
        catch (Exception ex) { await Dialogs.Error(this, "Права не сохранены: " + Db.FriendlyError(ex)); }
    }
}
