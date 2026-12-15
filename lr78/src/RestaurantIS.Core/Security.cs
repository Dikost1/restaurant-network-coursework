using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace RestaurantIS.Core;

/// <summary>
/// Хеширование паролей: PBKDF2 (RFC 8018) на основе HMAC-SHA256, 100 000 итераций, случайная соль 16 байт.
/// В таблице app_user хранится строка «pbkdf2-sha256$итерации$соль$хеш»; сам пароль нигде не сохраняется.
/// </summary>
public static class PasswordHasher
{
    const int Iterations = 100_000, SaltSize = 16, HashSize = 32;
    const string Prefix = "pbkdf2-sha256";

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Prefix}${Iterations}${Convert.ToHexString(salt)}${Convert.ToHexString(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix) return false;
        int iterations = int.Parse(parts[1]);
        byte[] salt = Convert.FromHexString(parts[2]), expected = Convert.FromHexString(parts[3]);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);   // сравнение за постоянное время
    }

    /// <summary>Требования к паролю: не короче 8 символов, буквы и цифры. Возвращает текст ошибки или null.</summary>
    public static string? CheckStrength(string password, string? login = null)
    {
        if (password.Length < 8) return "Пароль должен содержать не менее 8 символов.";
        if (!Regex.IsMatch(password, @"\p{L}")) return "Пароль должен содержать хотя бы одну букву.";
        if (!Regex.IsMatch(password, @"\d")) return "Пароль должен содержать хотя бы одну цифру.";
        if (login != null && password.Contains(login, StringComparison.OrdinalIgnoreCase))
            return "Пароль не должен содержать логин.";
        return null;
    }
}
