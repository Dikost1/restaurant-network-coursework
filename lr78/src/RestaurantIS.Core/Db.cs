using Microsoft.Data.Sqlite;

namespace RestaurantIS.Core;

/// <summary>Результат запроса: имена столбцов и строки (DBNull заменён на null).</summary>
public sealed class QueryResult
{
    public List<string> Columns { get; } = new();
    public List<object?[]> Rows { get; } = new();
}

/// <summary>Подключение к базе SQLite (ADO.NET-провайдер Microsoft.Data.Sqlite).</summary>
public sealed class Db : IDisposable
{
    public string Path { get; }
    public bool ReadOnly { get; }
    public SqliteConnection Connection { get; }

    public Db(string path, bool readOnly = false)
    {
        Path = path;
        ReadOnly = readOnly;
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite,
            ForeignKeys = true,          // PRAGMA foreign_keys = ON для каждого подключения
            Pooling = false,
        }.ToString();
        Connection = new SqliteConnection(cs);
        Connection.Open();
    }

    SqliteCommand Command(string sql, IReadOnlyDictionary<string, object?>? args)
    {
        var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        if (args != null)
            foreach (var (name, value) in args)
                cmd.Parameters.AddWithValue(name.StartsWith('@') ? name : "@" + name, value ?? DBNull.Value);
        return cmd;
    }

    public QueryResult Query(string sql, IReadOnlyDictionary<string, object?>? args = null)
    {
        using var cmd = Command(sql, args);
        using var rd = cmd.ExecuteReader();
        var res = new QueryResult();
        for (int i = 0; i < rd.FieldCount; i++) res.Columns.Add(rd.GetName(i));
        while (rd.Read())
        {
            var row = new object?[rd.FieldCount];
            for (int i = 0; i < rd.FieldCount; i++) row[i] = rd.IsDBNull(i) ? null : rd.GetValue(i);
            res.Rows.Add(row);
        }
        return res;
    }

    public int Execute(string sql, IReadOnlyDictionary<string, object?>? args = null)
    {
        using var cmd = Command(sql, args);
        return cmd.ExecuteNonQuery();
    }

    public object? Scalar(string sql, IReadOnlyDictionary<string, object?>? args = null)
    {
        using var cmd = Command(sql, args);
        var v = cmd.ExecuteScalar();
        return v is DBNull ? null : v;
    }

    public long LastInsertId => Convert.ToInt64(Scalar("SELECT last_insert_rowid()"));

    public SqliteTransaction BeginTransaction() => Connection.BeginTransaction();

    public bool TableExists(string name) =>
        Convert.ToInt64(Scalar("SELECT count(*) FROM sqlite_schema WHERE type = 'table' AND name = @n",
            new Dictionary<string, object?> { ["n"] = name })) > 0;

    public void Dispose() => Connection.Dispose();

    /// <summary>Перевод ошибок SQLite в понятные пользователю сообщения.</summary>
    public static string FriendlyError(Exception ex)
    {
        if (ex is not SqliteException se) return ex.Message;
        // Текст сообщения SQLite находится между кавычками: SQLite Error 19: '...'.
        string m = se.Message;
        int q = m.IndexOf('\'');
        string text = q >= 0 ? m[(q + 1)..].TrimEnd('.', '\'') : m;
        if (text.StartsWith("FOREIGN KEY constraint failed"))
            return "Операция нарушает ссылочную целостность: запись используется в других таблицах " +
                   "или ссылается на несуществующую запись.";
        if (text.StartsWith("UNIQUE constraint failed"))
            return "Запись с такими значениями уже существует (нарушена уникальность: " + text[(text.IndexOf(':') + 1)..].Trim() + ").";
        if (text.StartsWith("CHECK constraint failed"))
            return "Значения не прошли проверку ограничения базы данных (CHECK): " + text[(text.IndexOf(':') + 1)..].Trim() + ".";
        if (text.StartsWith("NOT NULL constraint failed"))
            return "Не заполнено обязательное поле: " + text[(text.IndexOf(':') + 1)..].Trim() + ".";
        if (text.StartsWith("attempt to write a readonly database"))
            return "База данных открыта только для чтения.";
        if (text.StartsWith("not authorized"))
            return "Недостаточно прав для выполнения запроса.";
        return text;   // в том числе сообщения RAISE(ABORT, '...') из триггеров
    }
}
