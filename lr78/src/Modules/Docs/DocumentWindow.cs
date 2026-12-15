using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using RestaurantIS.Core;
using SQLitePCL;

namespace RestaurantIS.Modules.Docs;

/// <summary>Параметр документа (подставляется в запрос как @name).</summary>
public sealed record DocParam(string Name, string Label, ColType Type, string? LookupSql = null, Func<Db, object?>? Default = null);

/// <summary>
/// Окно выходного документа: параметры, текстовое поле с SQL-запросом, результат в виде таблицы,
/// экспорт в файл (CSV для MS Excel, HTML-документ для MS Word).
/// Запрос выполняется в отдельном подключении «только для чтения» с функцией авторизации SQLite,
/// которая разрешает только чтение данных и запрещает доступ к служебным таблицам пользователей.
/// </summary>
public sealed class DocumentWindow : Window
{
    readonly ModuleContext _ctx;
    readonly Db _ro;
    readonly string _title;
    readonly string? _headerSql;
    readonly string[] _totals;
    readonly List<DocParam> _params;
    readonly Dictionary<string, Func<object?>> _paramGetters = new();
    readonly TextBox _sql;
    readonly ResultGrid _grid = new();
    readonly TextBlock _docHeader = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 4, 12, 4) };
    readonly TextBlock _totalText = new() { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Muted };
    readonly strdelegate_authorizer _authorizer;
    readonly delegate_progress _progress;
    readonly Stopwatch _runTimer = new();
    bool _timedOut;
    /// <summary>Наибольшее время выполнения запроса: бесконечный рекурсивный запрос не должен «повесить» программу.</summary>
    static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);
    List<(string Key, string Value)> _headerFields = new();
    QueryResult? _result;
    string? _denied;

    public ResultGrid Result => _grid;
    public string SqlText { get => _sql.Text ?? ""; set => _sql.Text = value; }

    public DocumentWindow(ModuleContext ctx, string title, string description, string sql, IEnumerable<DocParam>? parameters = null,
        string? headerSql = null, string[]? totals = null)
    {
        _ctx = ctx;
        _title = title;
        _headerSql = headerSql;
        _totals = totals ?? Array.Empty<string>();
        _params = parameters?.ToList() ?? new();
        _ro = new Db(ctx.Db.Path, readOnly: true);
        _authorizer = Authorize;
        raw.sqlite3_set_authorizer(_ro.Connection.Handle, _authorizer, null);
        // Обработчик хода выполнения: ненулевой результат прерывает запрос (SQLITE_INTERRUPT)
        _progress = _ =>
        {
            if (!_runTimer.IsRunning || _runTimer.Elapsed <= QueryTimeout) return 0;
            _timedOut = true;
            return 1;
        };
        raw.sqlite3_progress_handler(_ro.Connection.Handle, 10_000, _progress, null);
        Closed += (_, _) => _ro.Dispose();

        Title = "Документ: " + title;
        Width = 1100;
        Height = 760;
        MinWidth = 700;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // Параметры документа
        var paramPanel = new WrapPanel { Margin = new Thickness(12, 8, 12, 0) };
        foreach (var p in _params)
        {
            paramPanel.Children.Add(new TextBlock { Text = p.Label + ":", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            var (control, getter) = ParamEditor(p);
            control.Margin = new Thickness(0, 0, 16, 6);
            paramPanel.Children.Add(control);
            _paramGetters[p.Name] = getter;
        }

        _sql = new TextBox
        {
            Text = sql.Trim(), AcceptsReturn = true, AcceptsTab = true, FontFamily = Ui.Mono, FontSize = 13, TextWrapping = TextWrapping.NoWrap,
            Height = 170, Margin = new Thickness(12, 4, 12, 6),
        };
        var sqlBox = new StackPanel();
        sqlBox.Children.Add(new TextBlock
        {
            Text = "Текст запроса (можно изменить; разрешены только запросы SELECT, параметры задаются как @имя):",
            Margin = new Thickness(12, 6, 12, 0), Foreground = Ui.Muted, FontSize = 12,
        });
        sqlBox.Children.Add(_sql);

        var tools = new WrapPanel { Margin = new Thickness(12, 0, 12, 6) };
        tools.Children.Add(Ui.Button("Выполнить", (_, _) => Run(), "Выполнить запрос (F9 или Ctrl+Enter)", accent: true));
        tools.Children.Add(Ui.Button("Экспорт в Excel (CSV)…", async (_, _) => await Export("csv"), "Сохранить результат в файл CSV"));
        tools.Children.Add(Ui.Button("Экспорт в Word (HTML)…", async (_, _) => await Export("html"), "Сохранить документ в файл HTML, открывается в MS Word"));
        tools.Children.Add(Ui.Button("Закрыть", (_, _) => Close()));

        var top = new StackPanel();
        top.Children.Add(Ui.Header(title, description));
        if (_params.Count > 0) top.Children.Add(paramPanel);
        top.Children.Add(sqlBox);
        top.Children.Add(tools);
        top.Children.Add(_docHeader);

        var bottomPanel = new DockPanel();
        DockPanel.SetDock(_totalText, Dock.Right);
        bottomPanel.Children.Add(_totalText);
        bottomPanel.Children.Add(_status);
        var bottom = Ui.StatusBar(bottomPanel);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(bottom);
        root.Children.Add(new Border { Margin = new Thickness(12, 0, 12, 8), Child = _grid });
        Content = root;

        if (!string.IsNullOrWhiteSpace(sql)) Run();
    }

    (Control, Func<object?>) ParamEditor(DocParam p)
    {
        object? def = p.Default?.Invoke(_ctx.Db);
        switch (p.Type)
        {
            case ColType.Lookup:
            {
                var items = _ctx.Db.Query(p.LookupSql!).Rows.Select(r => new LookupItem(r[0], r[1]?.ToString() ?? "")).ToList();
                var cb = new ComboBox { ItemsSource = items, MinWidth = 320, MaxDropDownHeight = 360 };
                cb.SelectedItem = items.FirstOrDefault(i => Equals(Convert.ToString(i.Id), Convert.ToString(def))) ?? items.FirstOrDefault();
                cb.SelectionChanged += (_, _) => { if (IsLoaded) Run(); };
                return (cb, () => (cb.SelectedItem as LookupItem)?.Id);
            }
            case ColType.Date:
            {
                var dp = new CalendarDatePicker
                {
                    SelectedDate = def is string s ? DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture) : DateTime.Today,
                    SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd.MM.yyyy", Width = 150,
                };
                return (dp, () => dp.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            default:
            {
                var tb = new TextBox { Text = Convert.ToString(def, CultureInfo.InvariantCulture), Width = 120 };
                return (tb, () =>
                    double.TryParse((tb.Text ?? "").Trim().Replace(" ", "").Replace("\u00a0", "").Replace(',', '.'), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) ? d : new InvalidParam(tb.Text));
            }
        }
    }

    /// <summary>Значение параметра, которое не удалось преобразовать в число.</summary>
    sealed record InvalidParam(string? Text);
    sealed class ParamException(string message) : Exception(message);

    /// <summary>Проверка параметров документа перед выполнением запроса. Возвращает текст ошибки или null.</summary>
    string? CheckParams(IReadOnlyDictionary<string, object?> values)
    {
        foreach (var p in _params)
        {
            values.TryGetValue(p.Name, out var v);
            switch (p.Type)
            {
                case ColType.Decimal when v is InvalidParam:
                    return $"«{p.Label}»: введите число.";
                case ColType.Decimal when v is double d && d < 0:
                    return $"«{p.Label}»: значение не может быть отрицательным.";
                case ColType.Date when v == null:
                    return $"«{p.Label}»: укажите дату.";
                case ColType.Lookup when v == null:
                    return $"«{p.Label}»: выберите значение из списка.";
            }
        }
        if (values.TryGetValue("date_from", out var from) && values.TryGetValue("date_to", out var to) &&
            from is string f && to is string t && string.CompareOrdinal(f, t) > 0)
            return "Начало периода не может быть позже его окончания.";
        return null;
    }

    /// <summary>Функция авторизации SQLite: разрешено только чтение; служебные таблицы — только администратору.</summary>
    int Authorize(object userData, int action, string table, string column, string dbName, string inner)
    {
        const int OK = 0, DENY = 1;
        const int READ = 20, SELECT = 21, FUNCTION = 31, RECURSIVE = 33;
        switch (action)
        {
            case SELECT or FUNCTION or RECURSIVE:
                return OK;
            case READ:
                if (!_ctx.Session.User.IsAdmin && table != null && table.StartsWith("app_user", StringComparison.OrdinalIgnoreCase))
                {
                    _denied = $"нет доступа к служебной таблице {table}";
                    return DENY;
                }
                return OK;
            default:
                _denied = "в окне документа разрешены только запросы на выборку данных (SELECT)";
                return DENY;
        }
    }

    Dictionary<string, object?> ParamValues()
    {
        var values = _paramGetters.ToDictionary(p => p.Key, p => p.Value());
        // Параметры, которые пользователь добавил в текст запроса сам, но не задал, получают NULL
        foreach (Match m in Regex.Matches(_sql.Text ?? "", @"@(\w+)"))
            values.TryAdd(m.Groups[1].Value, null);
        return values;
    }

    public void Run()
    {
        string sql = _sql.Text ?? "";
        string stripped = Regex.Replace(sql, @"--[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline).Trim();
        if (!Regex.IsMatch(stripped, @"^(SELECT|WITH)\b", RegexOptions.IgnoreCase))
        {
            _status.Text = "Ошибка: разрешены только запросы SELECT (WITH … SELECT). Изменение данных из окна документа запрещено.";
            _result = null;
            _grid.SetRows(new List<GridRow>());
            _totalText.Text = "";
            _status.Foreground = Ui.ErrorBrush;
            return;
        }
        var sw = Stopwatch.StartNew();
        try
        {
            _denied = null;
            _timedOut = false;
            var args = ParamValues();
            if (CheckParams(args) is { } paramError) throw new ParamException(paramError);
            _runTimer.Restart();
            _result = _ro.Query(sql, args);
            _grid.SetColumns(_result.Columns.Select((c, i) => (c, _result.Rows.Count > 0 && _result.Rows.All(r => r[i] is null or long or double))));
            _grid.SetRows(ResultGrid.FromQuery(_result));
            _headerFields = new();
            if (_headerSql != null)
            {
                var h = _ro.Query(_headerSql, args);
                if (h.Rows.Count > 0)
                    _headerFields = h.Columns.Select((c, i) => (c, ResultGrid.Format(h.Rows[0][i]))).ToList();
            }
            _docHeader.Text = string.Join("\n", _headerFields.Select(f => $"{f.Key}: {f.Value}"));
            _docHeader.IsVisible = _headerFields.Count > 0;
            _totalText.Text = string.Join("    ", TotalValues().Select(t => $"Итого «{t.Column}»: {t.Value}"));
            _status.Foreground = Ui.Muted;
            _status.Text = $"Строк: {_result.Rows.Count}. Время выполнения: {sw.ElapsedMilliseconds} мс. Сортировка — щелчок по заголовку столбца.";
        }
        catch (Exception ex)
        {
            _result = null;
            _grid.SetRows(new List<GridRow>());
            _totalText.Text = "";
            _status.Foreground = Ui.ErrorBrush;
            _status.Text = ex is ParamException
                ? "Ошибка в параметрах документа: " + ex.Message
                : _timedOut
                    ? $"Запрос прерван: время выполнения превысило {QueryTimeout.TotalSeconds:0} с (проверьте условия, например, бесконечную рекурсию в WITH RECURSIVE)."
                    : "Ошибка выполнения запроса: " + (_denied ?? Db.FriendlyError(ex));
        }
        finally { _runTimer.Stop(); }
    }

    IEnumerable<(string Column, string Value)> TotalValues()
    {
        if (_result == null) yield break;
        foreach (var t in _totals)
        {
            int i = _result.Columns.IndexOf(t);
            if (i < 0) continue;
            double sum = _result.Rows.Sum(r => r[i] is null ? 0 : Convert.ToDouble(r[i], CultureInfo.InvariantCulture));
            yield return (t, sum.ToString("#,0.00", ResultGrid.Ru));
        }
    }

    async Task Export(string kind)
    {
        if (_result == null) { await Dialogs.Warning(this, "Сначала выполните запрос."); return; }
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить документ",
            SuggestedFileName = $"{_title} {DateTime.Now:yyyy-MM-dd}.{kind}",
            DefaultExtension = kind,
            FileTypeChoices = new[]
            {
                kind == "csv"
                    ? new FilePickerFileType("CSV для MS Excel") { Patterns = new[] { "*.csv" } }
                    : new FilePickerFileType("Документ HTML для MS Word") { Patterns = new[] { "*.html", "*.htm" } },
            },
        });
        if (file == null) return;
        try
        {
            await using var stream = await file.OpenWriteAsync();
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(kind == "csv" ? ToCsv() : ToHtml())).ToArray();
            await stream.WriteAsync(bytes);
            await Dialogs.Info(this, $"Документ сохранён в файл:\n{file.Path.LocalPath}", "Экспорт");
        }
        catch (Exception ex)
        {
            await Dialogs.Error(this, "Не удалось сохранить файл: " + ex.Message);
        }
    }

    /// <summary>CSV с разделителем «;» (формат, который MS Excel открывает в русской локали).</summary>
    public string ToCsv()
    {
        static string Q(string s) => s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendLine(Q(_title));
        foreach (var (k, v) in _headerFields) sb.AppendLine($"{Q(k)};{Q(v)}");
        if (_headerFields.Count > 0) sb.AppendLine();
        sb.AppendLine(string.Join(";", _grid.Headers.Select(h => Q(h))));
        foreach (var r in _grid.VisibleRows) sb.AppendLine(string.Join(";", r.Raw.Select(v => Q(v switch
        {
            double d => d.ToString(ResultGrid.Ru),
            null => "",
            _ => Convert.ToString(v, CultureInfo.InvariantCulture)!,
        }))));
        foreach (var (c, v) in TotalValues()) sb.AppendLine($"Итого {Q(c)};{Q(v)}");
        return sb.ToString();
    }

    /// <summary>HTML-документ: заголовок, реквизиты, таблица, итоги, подпись. Открывается в MS Word и браузере.</summary>
    public string ToHtml()
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>").Append(E(_title)).Append("</title>");
        sb.Append("<style>body{font-family:'Times New Roman',serif;font-size:14pt;margin:2cm}h1{font-size:16pt;text-align:center}" +
                  "table{border-collapse:collapse;width:100%;font-size:12pt}th,td{border:1px solid #000;padding:3px 6px}" +
                  "th{background:#e7eef6}td.n{text-align:right}.meta{margin:0 0 12pt}.sign{margin-top:24pt}</style></head><body>");
        sb.Append("<p style=\"text-align:right;font-size:11pt\">Сеть ресторанов. Информационная система</p>");
        sb.Append("<h1>").Append(E(_title)).Append("</h1>");
        if (_headerFields.Count > 0)
        {
            sb.Append("<div class=\"meta\">");
            foreach (var (k, v) in _headerFields) sb.Append("<div><b>").Append(E(k)).Append(":</b> ").Append(E(v)).Append("</div>");
            sb.Append("</div>");
        }
        sb.Append("<table><tr>");
        foreach (var h in _grid.Headers) sb.Append("<th>").Append(E(h)).Append("</th>");
        sb.Append("</tr>");
        foreach (var r in _grid.VisibleRows)
        {
            sb.Append("<tr>");
            for (int i = 0; i < r.Text.Length; i++)
                sb.Append(r.Raw[i] is long or double ? "<td class=\"n\">" : "<td>").Append(E(r.Text[i])).Append("</td>");
            sb.Append("</tr>");
        }
        sb.Append("</table>");
        foreach (var (c, v) in TotalValues()) sb.Append("<p><b>Итого «").Append(E(c)).Append("»:</b> ").Append(E(v)).Append("</p>");
        sb.Append("<p class=\"sign\">Документ сформирован ").Append(DateTime.Now.ToString("dd.MM.yyyy HH:mm", ResultGrid.Ru))
          .Append(", пользователь: ").Append(E(_ctx.Session.User.FullName)).Append(" (").Append(E(_ctx.Session.User.Login)).Append(")</p>");
        sb.Append("<p>Подпись ____________________</p></body></html>");
        return sb.ToString();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F9 || (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))) { Run(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnKeyDown(e);
    }
}
