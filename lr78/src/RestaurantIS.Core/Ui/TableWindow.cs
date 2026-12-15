using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace RestaurantIS.Core;

/// <summary>
/// Универсальная форма работы с таблицей: просмотр, добавление, изменение, удаление, поиск, сортировка,
/// переход к связанным (подчинённым) таблицам. Доступность операций определяется правами R/W/E/D.
/// </summary>
public sealed class TableWindow : Window
{
    readonly ModuleContext _ctx;
    readonly TableSpec _spec;
    readonly string? _fixedColumn;
    readonly object? _fixedValue;
    readonly ResultGrid _grid = new();
    readonly TextBox _search = new() { Watermark = "Текст для поиска", Width = 220 };
    readonly ComboBox _searchColumn = new() { Width = 190 };
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly List<Control> _needSelection = new();
    Button? _btnEdit;

    public Rights Rights { get; }
    public ResultGrid ResultGrid => _grid;

    public TableWindow(ModuleContext ctx, TableSpec spec, string? fixedColumn = null, object? fixedValue = null, string? fixedCaption = null)
    {
        _ctx = ctx;
        _spec = spec;
        _fixedColumn = fixedColumn;
        _fixedValue = fixedValue;
        Rights = spec.ReadOnly ? ctx.Rights with { W = false, E = false, D = false } : ctx.Rights;

        Title = fixedCaption != null ? $"{spec.Title} — {fixedCaption}" : spec.Title;
        Width = 1100;
        Height = 640;
        MinWidth = 640;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // Меню «Команды» дублирует кнопки панели инструментов и показывает «горячие» клавиши
        var commands = new MenuItem { Header = "_Команды" };
        commands.Items.Add(MenuCmd("Добавить", "Insert", Rights.W, (_, _) => AddRecord()));
        commands.Items.Add(MenuCmd(Rights.E ? "Изменить" : "Просмотреть", "F2", true, (_, _) => EditSelected(), needsRow: true));
        commands.Items.Add(MenuCmd("Удалить", "Delete", Rights.D, (_, _) => DeleteSelected(), needsRow: true));
        commands.Items.Add(new Separator());
        commands.Items.Add(MenuCmd("Найти", "Ctrl+F", true, (_, _) => _search.Focus()));
        commands.Items.Add(MenuCmd("Обновить", "F5", true, (_, _) => Reload()));
        commands.Items.Add(new Separator());
        commands.Items.Add(MenuCmd("Закрыть", "Esc", true, (_, _) => Close()));
        var menu = new Menu();
        menu.Items.Add(commands);
        if (spec.Details.Count > 0)
        {
            var related = new MenuItem { Header = "_Связанные данные" };
            foreach (var d in spec.Details)
                related.Items.Add(MenuCmd(d.Title, null, true, (_, _) => OpenDetail(d), needsRow: true));
            menu.Items.Add(related);
        }

        // Панель инструментов
        var tools = new WrapPanel { Margin = new Thickness(10, 8, 10, 4), Orientation = Orientation.Horizontal };
        var add = Ui.Button("Добавить", (_, _) => AddRecord(), "Добавить запись (Insert)", accent: true);
        add.IsEnabled = Rights.W;
        _btnEdit = Ui.Button(Rights.E ? "Изменить" : "Просмотр", (_, _) => EditSelected(), "Изменить выбранную запись (F2, Enter, двойной щелчок)");
        var del = Ui.Button("Удалить", (_, _) => DeleteSelected(), "Удалить выбранную запись (Delete)");
        del.IsEnabled = Rights.D;
        var refresh = Ui.Button("Обновить", (_, _) => Reload(), "Перечитать данные из базы (F5)");
        tools.Children.Add(add);
        tools.Children.Add(_btnEdit);
        tools.Children.Add(del);
        tools.Children.Add(refresh);
        _needSelection.Add(_btnEdit);
        if (Rights.D) _needSelection.Add(del);
        foreach (var d in spec.Details)
        {
            var b = Ui.Button(d.Title + "…", (_, _) => OpenDetail(d), "Открыть связанную таблицу для выбранной записи");
            tools.Children.Add(b);
            _needSelection.Add(b);
        }

        var searchPanel = new WrapPanel { Margin = new Thickness(10, 0, 10, 8), Orientation = Orientation.Horizontal };
        searchPanel.Children.Add(new TextBlock { Text = "Поиск:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _search.Margin = new Thickness(0, 0, 6, 0);
        _searchColumn.Margin = new Thickness(0, 0, 6, 0);
        searchPanel.Children.Add(_search);
        searchPanel.Children.Add(_searchColumn);
        searchPanel.Children.Add(Ui.Button("Найти", (_, _) => ApplySearch(), "Отобрать записи, содержащие текст (Enter)"));
        searchPanel.Children.Add(Ui.Button("Сбросить", (_, _) => { _search.Text = ""; ApplySearch(); }, "Показать все записи"));
        _search.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ApplySearch(); e.Handled = true; } };

        // Столбцы таблицы: № записи и видимые столбцы описания
        var visible = spec.Columns.Where(c => c.ShowInGrid && c.Name != fixedColumn).ToList();
        var headers = new List<(string, bool)> { (spec.KeyHeader, true) };
        headers.AddRange(visible.Select(c => (c.Header, c.Type is ColType.Int or ColType.Decimal)));
        _grid.SetColumns(headers);
        _grid.Compact = ctx.Session.Settings.CompactGrid;
        _searchColumn.ItemsSource = new[] { "во всех столбцах" }.Concat(headers.Select(h => "в столбце «" + h.Item1 + "»")).ToList();
        _searchColumn.SelectedIndex = 0;
        _grid.RowActivated += _ => EditSelected();
        _grid.SelectionChanged += UpdateButtons;

        var top = new StackPanel();
        top.Children.Add(menu);
        top.Children.Add(Ui.Header(Title, spec.Description));
        top.Children.Add(tools);
        top.Children.Add(searchPanel);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        var status = Ui.StatusBar(_status);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(status);
        root.Children.Add(_grid);
        Content = root;

        Reload();
        UpdateButtons();
    }

    MenuItem MenuCmd(string header, string? gesture, bool enabled, EventHandler<RoutedEventArgs> click, bool needsRow = false)
    {
        var mi = new MenuItem { Header = header, IsEnabled = enabled };
        if (gesture != null) mi.InputGesture = KeyGesture.Parse(gesture == "Esc" ? "Escape" : gesture);
        mi.Click += click;
        if (needsRow && enabled) _needSelection.Add(mi);
        return mi;
    }

    void UpdateButtons()
    {
        bool has = _grid.Selected != null;
        foreach (var c in _needSelection) c.IsEnabled = has;
        UpdateStatus();
    }

    void UpdateStatus() =>
        _status.Text = $"Записей: {_grid.Visible} из {_grid.Total}    |    Сортировка: {_grid.SortDescription}    |    " +
                       $"Права: {Rights}    |    Пользователь: {_ctx.Session.User.Login}";

    /// <summary>Поиск текста во всех (column = -1) или в одном столбце.</summary>
    public void Search(string text, int column = -1)
    {
        _search.Text = text;
        _searchColumn.SelectedIndex = column + 1;
        ApplySearch();
    }

    void ApplySearch()
    {
        _grid.SetFilter(_search.Text ?? "", _searchColumn.SelectedIndex - 1);
        UpdateStatus();
    }

    /// <summary>Чтение данных из базы. Значения внешних ключей заменяются названиями из справочников.</summary>
    public void Reload()
    {
        try
        {
            var args = _fixedColumn != null ? new Dictionary<string, object?> { ["fixed"] = _fixedValue } : null;
            var data = _ctx.Db.Query(_spec.BuildSelect(_fixedColumn), args);
            int n = _spec.Columns.Count;
            var lookupPos = _spec.Columns.Where(c => c.IsLookup).Select((c, i) => (c.Name, Pos: n + 1 + i)).ToDictionary(x => x.Name, x => x.Pos);
            var visible = _spec.Columns.Select((c, i) => (c, i)).Where(x => x.c.ShowInGrid && x.c.Name != _fixedColumn).ToList();
            var rows = data.Rows.Select(r =>
            {
                var text = new List<string> { ResultGrid.Format(r[0]) };
                var keys = new List<object?> { r[0] };
                foreach (var (c, i) in visible)
                {
                    object? v = c.IsLookup ? r[lookupPos[c.Name]] : r[i + 1];
                    text.Add(ResultGrid.Format(v, c.Type));
                    keys.Add(v);
                }
                return new GridRow { Raw = r, Text = text.ToArray(), SortKeys = keys.ToArray() };
            }).ToList();
            _grid.SetRows(rows);
            ApplySearch();
        }
        catch (Exception ex)
        {
            _ = Dialogs.Error(this, "Не удалось прочитать данные: " + Db.FriendlyError(ex));
        }
    }

    Dictionary<string, object?> RowValues(GridRow row) =>
        _spec.Columns.Select((c, i) => (c.Name, Value: row.Raw[i + 1])).ToDictionary(x => x.Name, x => x.Value);

    /// <summary>Значения по умолчанию для новой записи.</summary>
    public Dictionary<string, object?> DefaultValues()
    {
        var values = new Dictionary<string, object?>();
        foreach (var c in _spec.Columns)
        {
            object? v = null;
            try { v = c.Default?.Invoke(_ctx.Db); } catch { /* значение по умолчанию не обязательно */ }
            values[c.Name] = v;
        }
        if (_fixedColumn != null) values[_fixedColumn] = _fixedValue;
        return values;
    }

    public EditWindow CreateEditor(EditMode mode, GridRow? row, IReadOnlyDictionary<string, object?>? overrides = null)
    {
        var values = mode == EditMode.Add ? DefaultValues() : RowValues(row!);
        if (overrides != null) foreach (var (k, v) in overrides) values[k] = v;
        object? key = row?.Raw[0];
        var w = new EditWindow(_ctx.Db, _spec, mode, values, v => mode == EditMode.Add ? Insert(v) : Update(key!, v), _fixedColumn);
        w.Closed += (_, _) =>
        {
            if (!w.Saved) return;
            Reload();
            if (_lastKey != null) _grid.Select(_lastKey);
        };
        return w;
    }

    string? Insert(Dictionary<string, object?> v)
    {
        if (_spec.DbCheck?.Invoke(_ctx.Db, v, null) is { } err) return err;
        var cols = _spec.Columns.Where(c => !c.ReadOnly).Select(c => c.Name).ToList();
        _ctx.Db.Execute($"INSERT INTO {_spec.Table} ({string.Join(", ", cols)}) VALUES ({string.Join(", ", cols.Select(c => "@" + c))})",
            cols.ToDictionary(c => c, c => v[c]));
        _lastKey = _ctx.Db.LastInsertId;
        return null;
    }

    string? Update(object key, Dictionary<string, object?> v)
    {
        if (_spec.DbCheck?.Invoke(_ctx.Db, v, key) is { } err) return err;
        var cols = _spec.Columns.Where(c => !c.ReadOnly).Select(c => c.Name).ToList();
        var args = cols.ToDictionary(c => c, c => v[c]);
        args["__key"] = key;
        _ctx.Db.Execute($"UPDATE {_spec.Table} SET {string.Join(", ", cols.Select(c => $"{c} = @{c}"))} WHERE {_spec.Key} = @__key", args);
        _lastKey = key;
        return null;
    }

    object? _lastKey;

    async void AddRecord()
    {
        if (!Rights.W) return;
        var w = CreateEditor(EditMode.Add, null);
        WindowHost.Apply(w, _ctx.Session.Settings);
        await w.ShowDialog(this);
    }

    async void EditSelected()
    {
        if (_grid.Selected is not { } row) return;
        var w = CreateEditor(Rights.E ? EditMode.Edit : EditMode.View, row);
        WindowHost.Apply(w, _ctx.Session.Settings);
        await w.ShowDialog(this);
    }

    public async void DeleteSelected()
    {
        if (!Rights.D || _grid.Selected is not { } row) return;
        string name = row.Text.Length > 1 ? row.Text[1] : row.Text[0];
        if (_ctx.Session.Settings.ConfirmDelete &&
            !await Dialogs.Confirm(this, $"Удалить запись № {row.Text[0]} «{name}» из таблицы «{_spec.Title}»?"))
            return;
        try
        {
            _ctx.Db.Execute($"DELETE FROM {_spec.Table} WHERE {_spec.Key} = @k", new Dictionary<string, object?> { ["k"] = row.Raw[0] });
            Reload();
        }
        catch (Exception ex)
        {
            await Dialogs.Error(this, "Запись не удалена.\n" + Db.FriendlyError(ex));
        }
    }

    public TableWindow? OpenDetail(DetailSpec d)
    {
        if (_grid.Selected is not { } row) return null;
        // В подчинённом окне действуют права пользователя на соответствующий пункт меню, а не на родительскую таблицу:
        // иначе через «Рестораны → Подразделения → Работники» можно увидеть (или изменить) данные без прав на «Работники».
        var entry = _ctx.Session.Menu.FirstOrDefault(m => m.Function == d.MenuFunction && m.Dll != null);
        var rights = entry != null ? _ctx.Session.RightsFor(entry.Id) : Rights.None;
        if (!rights.R)
        {
            _ = Dialogs.Warning(this, $"Недостаточно прав для просмотра раздела «{d.Title}».");
            return null;
        }
        string caption = $"{_spec.RecordName ?? _spec.Title} № {row.Text[0]}" + (row.Text.Length > 1 ? $" ({row.Text[1]})" : "");
        var w = new TableWindow(_ctx.With(rights), d.Spec(), d.ForeignKey, row.Raw[0], caption);
        _ctx.Show(w);
        return w;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Insert: AddRecord(); e.Handled = true; break;
            case Key.F2: EditSelected(); e.Handled = true; break;
            case Key.Delete when !_search.IsFocused: DeleteSelected(); e.Handled = true; break;
            case Key.F5: Reload(); e.Handled = true; break;
            case Key.F when e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta): _search.Focus(); e.Handled = true; break;
            case Key.Escape: Close(); e.Handled = true; break;
        }
        base.OnKeyDown(e);
    }
}
