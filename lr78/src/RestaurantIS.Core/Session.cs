using System.Globalization;

namespace RestaurantIS.Core;

/// <summary>Права пользователя на пункт меню: R — чтение, W — добавление, E — изменение, D — удаление.</summary>
public sealed record Rights(bool R, bool W, bool E, bool D)
{
    public static readonly Rights All = new(true, true, true, true);
    public static readonly Rights None = new(false, false, false, false);
    public static readonly Rights ReadOnly = new(true, false, false, false);
    public override string ToString() => $"{(R ? "R" : "-")}{(W ? "W" : "-")}{(E ? "E" : "-")}{(D ? "D" : "-")}";
}

/// <summary>Строка таблицы app_menu.</summary>
public sealed record MenuEntry(int Id, int ParentId, string Name, string? Dll, string? Function, int Order)
{
    public bool HasChildren => Dll == null;
}

public sealed record AppUser(int Id, string Login, string FullName, string? Position, bool IsAdmin);

/// <summary>Персональные настройки интерфейса, хранятся в app_user_setting.</summary>
public sealed class UserSettings
{
    public double FontSize { get; set; } = 14;
    public string Theme { get; set; } = "Light";          // Light | Dark
    public bool ConfirmDelete { get; set; } = true;
    public bool CompactGrid { get; set; }

    public static UserSettings Load(Db db, int userId)
    {
        var s = new UserSettings();
        foreach (var r in db.Query("SELECT setting_key, setting_value FROM app_user_setting WHERE user_id = @u",
                     new Dictionary<string, object?> { ["u"] = userId }).Rows)
        {
            string v = r[1]?.ToString() ?? "";
            switch (r[0]?.ToString())
            {
                case "font_size": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) s.FontSize = f; break;
                case "theme": s.Theme = v; break;
                case "confirm_delete": s.ConfirmDelete = v == "1"; break;
                case "compact_grid": s.CompactGrid = v == "1"; break;
            }
        }
        return s;
    }

    public void Save(Db db, int userId)
    {
        var values = new Dictionary<string, string>
        {
            ["font_size"] = FontSize.ToString(CultureInfo.InvariantCulture),
            ["theme"] = Theme,
            ["confirm_delete"] = ConfirmDelete ? "1" : "0",
            ["compact_grid"] = CompactGrid ? "1" : "0",
        };
        using var tx = db.BeginTransaction();
        foreach (var (k, v) in values)
            db.Execute("INSERT INTO app_user_setting (user_id, setting_key, setting_value) VALUES (@u, @k, @v) " +
                       "ON CONFLICT (user_id, setting_key) DO UPDATE SET setting_value = excluded.setting_value",
                new Dictionary<string, object?> { ["u"] = userId, ["k"] = k, ["v"] = v });
        tx.Commit();
    }
}

/// <summary>Сеанс работы пользователя после успешной аутентификации.</summary>
public sealed class Session : IDisposable
{
    public Db Db { get; }
    public AppUser User { get; }
    public UserSettings Settings { get; }
    public IReadOnlyList<MenuEntry> Menu { get; }
    readonly Dictionary<int, Rights> _rights;
    public DateTime StartedAt { get; } = DateTime.Now;

    Session(Db db, AppUser user)
    {
        Db = db;
        User = user;
        Settings = UserSettings.Load(db, user.Id);
        Menu = db.Query("SELECT menu_id, parent_id, item_name, dll_name, function_name, sort_order FROM app_menu ORDER BY parent_id, sort_order")
            .Rows.Select(r => new MenuEntry(Convert.ToInt32(r[0]), Convert.ToInt32(r[1]), (string)r[2]!,
                r[3] as string, r[4] as string, Convert.ToInt32(r[5]))).ToList();
        _rights = db.Query("SELECT menu_id, r, w, e, d FROM app_user_right WHERE user_id = @u",
                new Dictionary<string, object?> { ["u"] = user.Id })
            .Rows.ToDictionary(r => Convert.ToInt32(r[0]),
                r => new Rights(Convert.ToInt32(r[1]) == 1, Convert.ToInt32(r[2]) == 1, Convert.ToInt32(r[3]) == 1, Convert.ToInt32(r[4]) == 1));
    }

    /// <summary>Аутентификация: поиск пользователя по логину и проверка хеша пароля.</summary>
    public static Session LogIn(string dbPath, string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login)) throw new UnauthorizedAccessException("Введите имя пользователя.");
        if (string.IsNullOrEmpty(password)) throw new UnauthorizedAccessException("Введите пароль.");
        var db = new Db(dbPath);
        try
        {
            var r = db.Query("SELECT user_id, login, full_name, position, is_admin, password_hash FROM app_user WHERE login = @l",
                new Dictionary<string, object?> { ["l"] = login.Trim() });
            if (r.Rows.Count == 0 || !PasswordHasher.Verify(password, (string)r.Rows[0][5]!))
                throw new UnauthorizedAccessException("Неверное имя пользователя или пароль.");
            var row = r.Rows[0];
            var user = new AppUser(Convert.ToInt32(row[0]), (string)row[1]!, (string)row[2]!, row[3] as string, Convert.ToInt32(row[4]) == 1);
            return new Session(db, user);
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    /// <summary>Права на пункт меню. Администратор имеет все права.</summary>
    public Rights RightsFor(int menuId) =>
        User.IsAdmin ? Rights.All : _rights.TryGetValue(menuId, out var r) ? r : Rights.None;

    /// <summary>Пункт виден, если у пользователя есть право R на него или на один из вложенных пунктов.</summary>
    public bool IsVisible(MenuEntry e)
    {
        if (e.Dll == "APP") return true;
        if (!e.HasChildren) return RightsFor(e.Id).R;
        return Menu.Where(c => c.ParentId == e.Id).Any(IsVisible);
    }

    public IEnumerable<MenuEntry> Children(int parentId) =>
        Menu.Where(m => m.ParentId == parentId).OrderBy(m => m.Order).Where(IsVisible);

    /// <summary>Смена пароля текущего пользователя.</summary>
    public void ChangePassword(string oldPassword, string newPassword, string confirm)
    {
        var stored = (string)Db.Scalar("SELECT password_hash FROM app_user WHERE user_id = @u",
            new Dictionary<string, object?> { ["u"] = User.Id })!;
        if (!PasswordHasher.Verify(oldPassword, stored)) throw new InvalidOperationException("Текущий пароль введён неверно.");
        if (newPassword != confirm) throw new InvalidOperationException("Новый пароль и подтверждение не совпадают.");
        if (newPassword == oldPassword) throw new InvalidOperationException("Новый пароль должен отличаться от текущего.");
        var err = PasswordHasher.CheckStrength(newPassword, User.Login);
        if (err != null) throw new InvalidOperationException(err);
        Db.Execute("UPDATE app_user SET password_hash = @h, password_changed_at = datetime('now','localtime') WHERE user_id = @u",
            new Dictionary<string, object?> { ["h"] = PasswordHasher.Hash(newPassword), ["u"] = User.Id });
    }

    public void Dispose() => Db.Dispose();
}
