using System.Globalization;
using System.Text.RegularExpressions;

namespace RestaurantIS.Core;

public enum ColType { Text, Int, Decimal, Date, Bool, Lookup, Choice }

/// <summary>Описание столбца таблицы: тип, ограничения ввода, значение по умолчанию, связь со справочником.</summary>
public sealed class ColumnSpec
{
    public required string Name { get; init; }
    public required string Header { get; init; }
    public ColType Type { get; init; } = ColType.Text;
    public bool Required { get; init; }
    public int MaxLength { get; init; }
    public string? Pattern { get; init; }
    public string? PatternHint { get; init; }
    public string? Watermark { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public bool MinExclusive { get; init; }
    /// <summary>Наибольшее число знаков после запятой (null — не ограничено).</summary>
    public int? Scale { get; init; }
    public string[]? Choices { get; init; }
    public bool Multiline { get; init; }
    public bool IsPassword { get; init; }
    public bool ShowInGrid { get; init; } = true;
    public bool ReadOnly { get; init; }

    // Внешний ключ на справочник: в таблице показывается не id, а LookupDisplay
    public string? LookupTable { get; init; }
    public string? LookupKey { get; init; }
    public string? LookupDisplay { get; init; }
    public string? LookupWhere { get; init; }

    /// <summary>Значение по умолчанию для новой записи.</summary>
    public Func<Db, object?>? Default { get; init; }

    /// <summary>Дополнительная проверка значения; возвращает текст ошибки или null.</summary>
    public Func<object?, string?>? Check { get; init; }

    public bool IsLookup => Type == ColType.Lookup;
}

/// <summary>Кнопка перехода к подчинённой таблице (например, «Состав поставки»).</summary>
/// <param name="MenuFunction">Функция пункта меню (app_menu.function_name), права на который действуют в подчинённом окне.</param>
public sealed record DetailSpec(string Title, Func<TableSpec> Spec, string ForeignKey, string MenuFunction);

/// <summary>Описание таблицы для универсальной формы работы с данными.</summary>
public sealed class TableSpec
{
    public required string Table { get; init; }
    public required string Title { get; init; }
    public required string Key { get; init; }
    public List<ColumnSpec> Columns { get; init; } = new();
    public List<DetailSpec> Details { get; init; } = new();
    public bool ReadOnly { get; init; }
    public string? Description { get; init; }
    public string? OrderBy { get; init; }
    public string KeyHeader { get; init; } = "№";
    /// <summary>Название одной записи для заголовков подчинённых окон (например, «Поставка»).</summary>
    public string? RecordName { get; init; }

    /// <summary>Проверка записи целиком (зависимости между полями); возвращает текст ошибки или null.</summary>
    public Func<IReadOnlyDictionary<string, object?>, string?>? RowCheck { get; init; }

    /// <summary>
    /// Проверка записи с обращением к базе данных (дубликаты, связь с другими таблицами) перед сохранением.
    /// Параметры: подключение, значения, ключ изменяемой записи (null — новая запись). Возвращает текст ошибки или null.
    /// </summary>
    public Func<Db, IReadOnlyDictionary<string, object?>, object?, string?>? DbCheck { get; init; }

    /// <summary>Заменить в сообщении SQLite имена столбцов («table.column») заголовками полей формы.</summary>
    public string Humanize(string message)
    {
        foreach (var c in Columns) message = message.Replace($"{Table}.{c.Name}", $"«{c.Header}»");
        return message;
    }

    public ColumnSpec Column(string name) => Columns.First(c => c.Name == name);

    /// <summary>Запрос просмотра: внешние ключи заменяются названиями из справочников.</summary>
    public string BuildSelect(string? fixedColumn)
    {
        var cols = new List<string> { $"t.{Key}" };
        cols.AddRange(Columns.Select(c => $"t.{c.Name}"));
        foreach (var c in Columns.Where(c => c.IsLookup))
            cols.Add($"(SELECT {c.LookupDisplay} FROM {c.LookupTable} WHERE {c.LookupTable}.{c.LookupKey} = t.{c.Name}) AS {c.Name}__name");
        string where = fixedColumn != null ? $" WHERE t.{fixedColumn} = @fixed" : "";
        return $"SELECT {string.Join(", ", cols)} FROM {Table} t{where} ORDER BY {OrderBy ?? "t." + Key}";
    }

    /// <summary>Проверка корректности значений перед сохранением. Возвращает список ошибок.</summary>
    public List<string> Validate(IReadOnlyDictionary<string, object?> values)
    {
        var errors = new List<string>();
        foreach (var c in Columns.Where(c => !c.ReadOnly))
        {
            values.TryGetValue(c.Name, out var v);
            string? s = v?.ToString();
            if (v == null || (v is string str && string.IsNullOrWhiteSpace(str)))
            {
                if (c.Required) errors.Add($"«{c.Header}»: поле обязательно для заполнения.");
                continue;
            }
            switch (c.Type)
            {
                case ColType.Text:
                    if (c.MaxLength > 0 && s!.Length > c.MaxLength)
                        errors.Add($"«{c.Header}»: не более {c.MaxLength} символов.");
                    if (c.Pattern != null && !Regex.IsMatch(s!, c.Pattern))
                        errors.Add($"«{c.Header}»: {c.PatternHint ?? "неверный формат"}.");
                    break;
                case ColType.Int:
                case ColType.Decimal:
                    double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    if (!double.IsFinite(d)) { errors.Add($"«{c.Header}»: введите число."); break; }
                    double maxValue = c.Max ?? 1e12;   // защита от «1e308» и подобных значений
                    if (c.Max == null && Math.Abs(d) > maxValue)
                        errors.Add($"«{c.Header}»: слишком большое значение.");
                    if (c.Scale is { } scale && Math.Round(d, scale) != d)
                        errors.Add($"«{c.Header}»: не более {scale} знак{(scale == 1 ? "а" : "ов")} после запятой.");
                    if (c.Min is { } min && (c.MinExclusive ? d <= min : d < min))
                        errors.Add($"«{c.Header}»: значение должно быть {(c.MinExclusive ? "больше" : "не меньше")} {min.ToString(CultureInfo.CurrentCulture)}.");
                    if (c.Max is { } max && d > max)
                        errors.Add($"«{c.Header}»: значение должно быть не больше {max.ToString(CultureInfo.CurrentCulture)}.");
                    break;
                case ColType.Date:
                    if (!DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        errors.Add($"«{c.Header}»: дата должна быть в формате ГГГГ-ММ-ДД.");
                    break;
                case ColType.Choice:
                    if (c.Choices != null && !c.Choices.Contains(s)) errors.Add($"«{c.Header}»: недопустимое значение.");
                    break;
            }
            if (c.Check?.Invoke(v) is { } custom) errors.Add($"«{c.Header}»: {custom}");
        }
        if (errors.Count == 0 && RowCheck?.Invoke(values) is { } rowError) errors.Add(rowError);
        return errors;
    }
}

/// <summary>Краткие конструкторы описаний столбцов.</summary>
public static class Col
{
    public static ColumnSpec Text(string name, string header, bool req = true, int max = 200, string? pattern = null,
        string? hint = null, string? watermark = null, object? def = null, bool multiline = false, Func<object?, string?>? check = null) =>
        new()
        {
            Name = name, Header = header, Required = req, MaxLength = max, Pattern = pattern, PatternHint = hint,
            Watermark = watermark, Default = def == null ? null : _ => def, Multiline = multiline, Check = check,
        };

    public static ColumnSpec Int(string name, string header, bool req = true, double? min = null, double? max = null, object? def = null) =>
        new() { Name = name, Header = header, Type = ColType.Int, Required = req, Min = min, Max = max, Default = def == null ? null : _ => def };

    public static ColumnSpec Dec(string name, string header, bool req = true, double? min = null, bool minExclusive = false, double? max = null, object? def = null, int? scale = null) =>
        new()
        {
            Name = name, Header = header, Type = ColType.Decimal, Required = req, Min = min, MinExclusive = minExclusive, Max = max,
            Default = def == null ? null : _ => def, Scale = scale,
        };

    /// <summary>Дата в формате ГГГГ-ММ-ДД; по умолчанию — текущая дата.</summary>
    public static ColumnSpec Date(string name, string header, bool req = true, bool today = true, Func<object?, string?>? check = null) =>
        new()
        {
            Name = name, Header = header, Type = ColType.Date, Required = req, Check = check,
            Default = today ? _ => DateTime.Today.ToString("yyyy-MM-dd") : null,
        };

    public static ColumnSpec Choice(string name, string header, string[] choices, bool req = true) =>
        new() { Name = name, Header = header, Type = ColType.Choice, Choices = choices, Required = req, Default = _ => choices[0] };

    /// <summary>Внешний ключ на справочник; по умолчанию выбирается первая (или заданная) запись справочника.</summary>
    public static ColumnSpec Lookup(string name, string header, string table, string key, string display, bool req = true,
        string? defaultWhere = null, string? where = null) =>
        new()
        {
            Name = name, Header = header, Type = ColType.Lookup, Required = req,
            LookupTable = table, LookupKey = key, LookupDisplay = display, LookupWhere = where,
            Default = !req ? null : db => db.Scalar(
                $"SELECT {key} FROM {table} {(defaultWhere != null ? "WHERE " + defaultWhere : where != null ? "WHERE " + where : "")} ORDER BY {display} LIMIT 1"),
        };

    // Часто используемые проверки. Цифры задаются как [0-9]: \d в .NET допускает любые цифры Unicode (например, ٠١٢).
    public const string Phone = @"^\+7[0-9]{10}$";
    public const string PhoneHint = "телефон в формате +7XXXXXXXXXX (12 символов)";
    public const string Account20 = @"^[0-9]{20}$";
    public const string Inn = @"^([0-9]{10}|[0-9]{12})$";
    public const string Bik = @"^04[0-9]{7}$";

    /// <summary>Часть ФИО: слово с прописной буквы, возможно двойное через дефис (Салтыков-Щедрин, Анна-Мария).</summary>
    const string NamePart = @"[А-ЯЁ][а-яё]+(-[А-ЯЁ][а-яё]+)?";
    /// <summary>ФИО: фамилия и имя, отчество необязательно; допускаются «оглы» / «кызы».</summary>
    public const string FullName = "^" + NamePart + " " + NamePart + "( " + NamePart + ")?( (оглы|кызы|Оглы|Кызы))?$";
    public const string FullNameHint = "фамилия, имя и (при наличии) отчество русскими буквами, каждое с прописной буквы";

    /// <summary>Полное число лет на дату today (с учётом високосных лет).</summary>
    public static int Age(DateTime birth, DateTime today)
    {
        int age = today.Year - birth.Year;
        if (today < birth.AddYears(age)) age--;
        return age;
    }

    /// <summary>Самая ранняя допустимая дата хозяйственных документов (поставок, заявок, отчётов, приказов).</summary>
    public static readonly DateTime MinDocumentDate = new(2000, 1, 1);

    public static Func<object?, string?> NotFuture => v =>
        !DateTime.TryParse(v?.ToString(), CultureInfo.InvariantCulture, out var d) ? null
        : d > DateTime.Today ? "дата не может быть в будущем."
        : d < MinDocumentDate ? $"дата не может быть раньше {MinDocumentDate:dd.MM.yyyy}."
        : null;
}
