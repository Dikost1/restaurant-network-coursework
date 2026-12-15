namespace RestaurantIS.Core;

/// <summary>Создание служебных таблиц и начальных данных при первом запуске.</summary>
public static class DbInitializer
{
    /// <summary>Учётные записи по умолчанию (пароль обязательно сменить после первого входа).</summary>
    public static readonly (string Login, string Password, string FullName, string Position, bool Admin)[] DefaultUsers =
    {
        ("admin",      "Admin2026",   "Ермаков Н. В.",               "Владелец сети (администратор)", true),
        ("kitchen",    "Kitchen2026", "Орлова Мария Ивановна",       "Заведующий кухней",             false),
        ("buyer",      "Buyer2026",   "Смирнов Илья Андреевич",      "Менеджер по закупкам",          false),
        ("accountant", "Account2026", "Кузнецова Ольга Петровна",    "Бухгалтер ресторана",           false),
    };

    // Права по умолчанию: пункт меню -> RWED. Администратор имеет все права без записей в таблице.
    static readonly Dictionary<string, Dictionary<int, string>> DefaultRights = new()
    {
        ["kitchen"] = new()
        {
            [2] = "R", [3] = "R",
            [13] = "R", [14] = "R", [15] = "R",
            [31] = "R", [33] = "RWE", [34] = "RWED",
            [41] = "R", [42] = "R", [45] = "RWED", [46] = "R",
            [62] = "R", [64] = "R",
            [71] = "R", [72] = "R",
        },
        ["buyer"] = new()
        {
            [2] = "R", [3] = "R",
            [11] = "RWE", [12] = "RWE", [13] = "R", [16] = "RWE",
            [31] = "R",
            [41] = "R", [42] = "RWE", [43] = "RWED", [44] = "RWED", [45] = "RE", [46] = "R",
            [61] = "R", [64] = "R", [66] = "R",
            [71] = "R", [72] = "R",
        },
        ["accountant"] = new()
        {
            [2] = "R", [3] = "R",
            [12] = "R", [17] = "RWE", [18] = "RWE", [19] = "RWE", [20] = "RWE", [21] = "RWE", [22] = "RWE",
            [31] = "R", [32] = "R", [35] = "RWE",
            [51] = "RWE", [52] = "RWE", [53] = "R",
            [63] = "R", [65] = "R", [66] = "R",
            [71] = "R", [72] = "R",
        },
    };

    public static void EnsureCreated(string dbPath)
    {
        if (!File.Exists(dbPath)) throw new FileNotFoundException("Файл базы данных не найден", dbPath);
        using var db = new Db(dbPath);
        if (!db.TableExists("app_menu")) CreateServiceTables(db);
        // Триггеры на изменение строк (добавлены по результатам тестирования) — создаются, если их ещё нет
        db.Execute(Resource("triggers_update.sql"));
    }

    static string Resource(string name)
    {
        using var stream = typeof(DbInitializer).Assembly.GetManifestResourceStream(name)!;
        return new StreamReader(stream).ReadToEnd();
    }

    static void CreateServiceTables(Db db)
    {
        string script = Resource("app_schema.sql");
        using var tx = db.BeginTransaction();
        db.Execute(script);
        foreach (var u in DefaultUsers)
        {
            db.Execute("INSERT INTO app_user (login, password_hash, full_name, position, is_admin) VALUES (@l, @h, @n, @p, @a)",
                new Dictionary<string, object?>
                {
                    ["l"] = u.Login, ["h"] = PasswordHasher.Hash(u.Password), ["n"] = u.FullName, ["p"] = u.Position, ["a"] = u.Admin ? 1 : 0,
                });
            long id = db.LastInsertId;
            if (!DefaultRights.TryGetValue(u.Login, out var rights)) continue;
            foreach (var (menuId, rwed) in rights)
                db.Execute("INSERT INTO app_user_right (user_id, menu_id, r, w, e, d) VALUES (@u, @m, @r, @w, @e, @d)",
                    new Dictionary<string, object?>
                    {
                        ["u"] = id, ["m"] = menuId,
                        ["r"] = rwed.Contains('R') ? 1 : 0, ["w"] = rwed.Contains('W') ? 1 : 0,
                        ["e"] = rwed.Contains('E') ? 1 : 0, ["d"] = rwed.Contains('D') ? 1 : 0,
                    });
        }
        tx.Commit();
    }

    /// <summary>Путь к базе: аргумент --db, переменная RESTAURANT_IS_DB или db/restaurant_is.sqlite рядом с программой и выше.</summary>
    public static string ResolveDbPath(string[] args)
    {
        int i = Array.IndexOf(args, "--db");
        if (i >= 0 && i + 1 < args.Length) return Path.GetFullPath(args[i + 1]);
        var env = Environment.GetEnvironmentVariable("RESTAURANT_IS_DB");
        if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "db", "restaurant_is.sqlite");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        return Path.Combine(AppContext.BaseDirectory, "db", "restaurant_is.sqlite");
    }
}
