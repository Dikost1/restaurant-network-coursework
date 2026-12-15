using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;

namespace RestaurantIS.Core;

/// <summary>Строка таблицы: исходные значения, отображаемый текст и ключи сортировки по каждому столбцу.</summary>
public sealed class GridRow
{
    public required object?[] Raw { get; init; }
    public required string[] Text { get; init; }
    public required object?[] SortKeys { get; init; }
}

/// <summary>
/// Таблица на основе DataGrid: сортировка по щелчку на заголовке столбца (по возрастанию / по убыванию),
/// поиск по всем или по выбранному столбцу.
/// </summary>
public sealed class ResultGrid : UserControl
{
    static readonly StringComparer RuComparer = StringComparer.Create(new CultureInfo("ru-RU"), true);
    public static readonly CultureInfo Ru = new("ru-RU");

    public DataGrid Grid { get; }
    List<GridRow> _all = new();
    List<GridRow> _view = new();
    readonly List<string> _headers = new();
    readonly Dictionary<DataGridColumn, int> _columnIndex = new();
    int _sortColumn = -1;
    bool _sortDesc;
    string _filter = "";
    int _filterColumn = -1;

    public event Action<GridRow>? RowActivated;
    public event Action? SelectionChanged;

    public ResultGrid()
    {
        Grid = new DataGrid
        {
            AutoGenerateColumns = false, IsReadOnly = true, CanUserSortColumns = true, CanUserResizeColumns = true,
            SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.All,
            HeadersVisibility = DataGridHeadersVisibility.Column, RowHeight = 30,
        };
        Grid.Sorting += OnSorting;
        Grid.DoubleTapped += (_, _) => { if (Selected is { } r) RowActivated?.Invoke(r); };
        Grid.SelectionChanged += (_, _) => SelectionChanged?.Invoke();
        Grid.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Selected is { } r) { RowActivated?.Invoke(r); e.Handled = true; }
        };
        Content = Grid;
    }

    public IReadOnlyList<string> Headers => _headers;
    public GridRow? Selected => Grid.SelectedItem as GridRow;
    public int Total => _all.Count;
    public int Visible => _view.Count;
    public IReadOnlyList<GridRow> VisibleRows => _view;
    public bool Compact { set => Grid.RowHeight = value ? 24 : 30; }

    public string SortDescription => _sortColumn < 0 ? "нет" : $"«{_headers[_sortColumn]}» {(_sortDesc ? "по убыванию" : "по возрастанию")}";

    public void SetColumns(IEnumerable<(string Header, bool Numeric)> columns)
    {
        Grid.Columns.Clear();
        _columnIndex.Clear();
        _headers.Clear();
        _sortColumn = -1;
        int i = 0;
        foreach (var (header, numeric) in columns)
        {
            var col = new DataGridTextColumn
            {
                Header = header, Binding = new Binding($"Text[{i}]"), SortMemberPath = $"Text[{i}]",
                Width = DataGridLength.Auto, MaxWidth = 380,
            };
            if (numeric) col.CellStyleClasses.Add("num");
            _columnIndex[col] = i;
            _headers.Add(header);
            Grid.Columns.Add(col);
            i++;
        }
    }

    public void SetRows(List<GridRow> rows)
    {
        object? selectedKey = Selected?.Raw[0];
        _all = rows;
        Refresh();
        if (selectedKey != null) Select(selectedKey);
    }

    public void Select(object key)
    {
        var row = _view.FirstOrDefault(r => Equals(Convert.ToString(r.Raw[0]), Convert.ToString(key)));
        if (row != null) { Grid.SelectedItem = row; Grid.ScrollIntoView(row, null); }
    }

    public void SetFilter(string text, int column)
    {
        _filter = text.Trim();
        _filterColumn = column;
        Refresh();
    }

    public void SortBy(int column, bool descending)
    {
        _sortColumn = column;
        _sortDesc = descending;
        Refresh();
    }

    void Refresh()
    {
        IEnumerable<GridRow> q = _all;
        if (_filter != "")
        {
            // Число ищется без учёта разделителей тысяч: «1250» находит «1 250»
            bool numeric = System.Text.RegularExpressions.Regex.IsMatch(_filter, @"^[0-9\s\u00a0\u202f.,\-]+$");
            string needle = numeric ? NoSeparators(_filter) : _filter;
            bool Match(string t) => t.Contains(_filter, StringComparison.CurrentCultureIgnoreCase) ||
                                    (numeric && NoSeparators(t).Contains(needle, StringComparison.Ordinal));
            q = q.Where(r => _filterColumn < 0 ? r.Text.Any(Match) : Match(r.Text[_filterColumn]));
        }
        var list = q.ToList();
        if (_sortColumn >= 0)
        {
            int c = _sortColumn;
            list.Sort((a, b) => Compare(a.SortKeys[c], b.SortKeys[c]) * (_sortDesc ? -1 : 1));
        }
        _view = list;
        Grid.ItemsSource = _view;
        foreach (var (col, idx) in _columnIndex)
            col.Header = _headers[idx] + (idx == _sortColumn ? (_sortDesc ? "  ▼" : "  ▲") : "");
    }

    static string NoSeparators(string s) => s.Replace(" ", "").Replace("\u00a0", "").Replace("\u202f", "");

    static int Compare(object? a, object? b)
    {
        if (a == null) return b == null ? 0 : -1;
        if (b == null) return 1;
        if (IsNumber(a) && IsNumber(b)) return Convert.ToDouble(a).CompareTo(Convert.ToDouble(b));
        return RuComparer.Compare(a.ToString(), b.ToString());
    }

    static bool IsNumber(object o) => o is long or int or double or decimal or float or short;

    void OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        e.Handled = true;   // сортировка выполняется самостоятельно, т.к. значения хранятся в массиве
        if (!_columnIndex.TryGetValue(e.Column, out int idx)) return;
        _sortDesc = idx == _sortColumn && !_sortDesc;
        _sortColumn = idx;
        Refresh();
    }

    /// <summary>Форматирование значения для показа в таблице.</summary>
    public static string Format(object? v, ColType? type = null) => v switch
    {
        null => "",
        double d => d.ToString("#,0.###", Ru),
        decimal m => m.ToString("#,0.###", Ru),
        long l when type == ColType.Bool => l == 1 ? "да" : "нет",
        long l => l.ToString("#,0", Ru),
        string s when type == ColType.Date && s.Length == 10 && s[4] == '-' => $"{s[8..10]}.{s[5..7]}.{s[..4]}",
        _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "",
    };

    /// <summary>Построить строки из результата произвольного запроса.</summary>
    public static List<GridRow> FromQuery(QueryResult r) =>
        r.Rows.Select(row => new GridRow { Raw = row, Text = row.Select(v => Format(v)).ToArray(), SortKeys = row }).ToList();
}
