using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace RestaurantIS.Core;

public enum EditMode { Add, Edit, View }

/// <summary>Элемент выпадающего списка справочника.</summary>
public sealed record LookupItem(object? Id, string Text)
{
    public override string ToString() => Text;
}

/// <summary>
/// Форма добавления / изменения / просмотра записи. Поля строятся по описанию таблицы (TableSpec):
/// текст — TextBox, дата — календарь, внешний ключ — выпадающий список значений справочника.
/// </summary>
public sealed class EditWindow : Window
{
    readonly TableSpec _spec;
    readonly Func<Dictionary<string, object?>, string?> _save;
    readonly Dictionary<string, Func<object?>> _getters = new();
    readonly TextBlock _errors = new() { Foreground = Ui.ErrorBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    public bool Saved { get; private set; }

    public EditWindow(Db db, TableSpec spec, EditMode mode, IReadOnlyDictionary<string, object?> values,
        Func<Dictionary<string, object?>, string?> save, string? lockedColumn = null)
    {
        _spec = spec;
        _save = save;
        string action = mode switch { EditMode.Add => "Добавление записи", EditMode.Edit => "Изменение записи", _ => "Просмотр записи" };
        Title = $"{spec.Title}: {action.ToLowerInvariant()}";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 780;
        CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(16, 12, 16, 4) };
        int row = 0;
        foreach (var c in spec.Columns)
        {
            values.TryGetValue(c.Name, out var v);
            bool readOnly = mode == EditMode.View || c.ReadOnly || c.Name == lockedColumn;
            var (control, getter) = CreateEditor(db, c, v, readOnly);
            _getters[c.Name] = getter;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock
            {
                Text = c.Header + (c.Required && !readOnly ? " *" : ""), VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 12, 4), MaxWidth = 210, TextWrapping = TextWrapping.Wrap,
            };
            Grid.SetRow(label, row);
            Grid.SetRow(control, row);
            Grid.SetColumn(control, 1);
            control.Margin = new Thickness(0, 4);
            grid.Children.Add(label);
            grid.Children.Add(control);
            row++;
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 10, 0, 0) };
        if (mode != EditMode.View)
        {
            var ok = new Button { Content = "Сохранить", IsDefault = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
            ok.Classes.Add("accent");
            ok.Click += (_, _) => TrySave();
            buttons.Children.Add(ok);
        }
        var cancel = new Button { Content = mode == EditMode.View ? "Закрыть" : "Отмена", IsCancel = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close(false);
        buttons.Children.Add(cancel);

        var hint = new TextBlock
        {
            Text = mode == EditMode.View ? "Только просмотр: недостаточно прав для изменения." : "* — обязательные поля. Enter — сохранить, Esc — отмена.",
            Foreground = Ui.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap,
        };
        var bottom = new StackPanel { Margin = new Thickness(16, 0, 16, 14) };
        bottom.Children.Add(hint);
        bottom.Children.Add(_errors);
        bottom.Children.Add(buttons);

        var root = new DockPanel();
        var header = Ui.Header(action, spec.Title);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(bottom);
        root.Children.Add(new ScrollViewer { Content = grid });
        Content = root;
    }

    static (Control, Func<object?>) CreateEditor(Db db, ColumnSpec c, object? value, bool readOnly)
    {
        switch (c.Type)
        {
            case ColType.Lookup:
            {
                var items = new List<LookupItem>();
                if (!c.Required) items.Add(new LookupItem(null, "(не задано)"));
                string where = c.LookupWhere != null ? " WHERE " + c.LookupWhere : "";
                foreach (var r in db.Query($"SELECT {c.LookupKey}, {c.LookupDisplay} FROM {c.LookupTable}{where} ORDER BY 2").Rows)
                    items.Add(new LookupItem(r[0], r[1]?.ToString() ?? ""));
                var cb = new ComboBox { ItemsSource = items, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = !readOnly, MaxDropDownHeight = 320 };
                cb.SelectedItem = items.FirstOrDefault(i => Equals(Convert.ToString(i.Id), Convert.ToString(value)));
                return (cb, () => (cb.SelectedItem as LookupItem)?.Id);
            }
            case ColType.Choice:
            {
                var items = (c.Required ? Array.Empty<string>() : new[] { "" }).Concat(c.Choices!).ToList();
                var cb = new ComboBox { ItemsSource = items, SelectedItem = value?.ToString() ?? items[0], HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = !readOnly };
                return (cb, () => cb.SelectedItem is string s && s != "" ? s : null);
            }
            case ColType.Bool:
            {
                var ch = new CheckBox { IsChecked = Convert.ToInt64(value ?? 0) == 1, IsEnabled = !readOnly };
                return (ch, () => ch.IsChecked == true ? 1L : 0L);
            }
            case ColType.Date:
            {
                DateTime? d = DateTime.TryParseExact(value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ? dt : null;
                var dp = new CalendarDatePicker
                {
                    SelectedDate = d, IsEnabled = !readOnly, HorizontalAlignment = HorizontalAlignment.Stretch,
                    SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd.MM.yyyy", Watermark = "ДД.ММ.ГГГГ",
                };
                // Дату можно набрать вручную. Календарь не принимает несуществующую дату (31.02) или текст («вчера») и
                // возвращает прежнее значение; чтобы ошибка не прошла незамеченной, она запоминается и показывается при сохранении.
                // Ошибка забывается, как только пользователь заново вводит дату (набирает, стирает или вставляет текст) или
                // выбирает её в календаре — даже если это та же дата, что была до ошибки (тогда SelectedDateChanged не возникает).
                // Возврат прежнего значения самим календарём — программное изменение, оно ошибку не сбрасывает.
                string? badText = null;
                dp.DateValidationError += (_, e) => { badText = e.Text; e.ThrowException = false; };
                dp.SelectedDateChanged += (_, _) => badText = null;
                dp.CalendarClosed += (_, _) => badText = null;
                const Avalonia.Interactivity.RoutingStrategies routes = Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble;
                dp.AddHandler(InputElement.TextInputEvent, (_, _) => badText = null, routes, handledEventsToo: true);
                dp.AddHandler(TextBox.PastingFromClipboardEvent, (_, _) => badText = null, routes, handledEventsToo: true);
                dp.AddHandler(InputElement.KeyDownEvent, (_, e) => { if (e.Key is Key.Back or Key.Delete) badText = null; }, routes, handledEventsToo: true);
                return (dp, () => badText != null
                    ? new InvalidValue(c.Header, $"«{badText}» — несуществующая дата или неверный формат (нужно ДД.ММ.ГГГГ)")
                    : dp.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            case ColType.Int:
            case ColType.Decimal:
            {
                var tb = new TextBox { Text = FormatNumber(value), IsReadOnly = readOnly, Watermark = c.Type == ColType.Int ? "целое число" : "число", HorizontalContentAlignment = HorizontalAlignment.Right };
                return (tb, () =>
                {
                    // Пробелы-разделители тысяч (в т. ч. неразрывные из таблицы) удаляются, запятая — десятичный разделитель
                    string s = (tb.Text ?? "").Trim().Replace(" ", "").Replace("\u00a0", "").Replace("\u202f", "").Replace(',', '.');
                    if (s == "") return null;
                    if (c.Type == ColType.Int)
                        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : new InvalidValue(c.Header, "введите целое число");
                    return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var dd) && double.IsFinite(dd)
                        ? dd : new InvalidValue(c.Header, "введите число");
                });
            }
            default:
            {
                var tb = new TextBox
                {
                    Text = value?.ToString(), IsReadOnly = readOnly, Watermark = c.Watermark, MaxLength = c.MaxLength > 0 ? c.MaxLength : 0,
                    AcceptsReturn = c.Multiline, PasswordChar = c.IsPassword ? '●' : default, TextWrapping = c.Multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = c.Multiline ? 64 : 0,
                };
                // Пароль сохраняется как введён (пробелы — часть пароля), остальные строки обрезаются
                if (c.IsPassword) return (tb, () => string.IsNullOrEmpty(tb.Text) ? null : tb.Text);
                return (tb, () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim());
            }
        }
    }

    static string? FormatNumber(object? v) => v switch
    {
        null => null,
        // Без округления: иначе при изменении записи значение 12.345 молча сохранилось бы как 12.35
        double d => d.ToString("0.############", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.############", CultureInfo.InvariantCulture),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture),
    };

    /// <summary>Значение, которое не удалось преобразовать к типу столбца.</summary>
    sealed record InvalidValue(string Header, string Message);

    public Dictionary<string, object?> CollectValues() => _getters.ToDictionary(g => g.Key, g => g.Value());

    void TrySave()
    {
        var values = CollectValues();
        var errors = values.Values.OfType<InvalidValue>().Select(i => $"«{i.Header}»: {i.Message}.").ToList();
        if (errors.Count == 0) errors = _spec.Validate(values);
        if (errors.Count > 0)
        {
            _errors.Text = "Исправьте ошибки:\n• " + string.Join("\n• ", errors);
            return;
        }
        try
        {
            var err = _save(values);
            if (err != null) { _errors.Text = _spec.Humanize(err); return; }
        }
        catch (Exception ex)
        {
            _errors.Text = "Ошибка сохранения: " + _spec.Humanize(Db.FriendlyError(ex));
            return;
        }
        Saved = true;
        Close(true);
    }

    /// <summary>Показать текст ошибок (для демонстрации проверки данных).</summary>
    public void Submit() => TrySave();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(false); e.Handled = true; }
        base.OnKeyDown(e);
    }
}
