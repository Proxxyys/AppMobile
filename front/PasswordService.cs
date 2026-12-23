using System.Security.Cryptography;

namespace front;

public static class PasswordService
{
    private const int Iterations = 600_000;
    private const string Prefix = "pbkdf2-sha256$"; //Метка для проверки на хеш

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Prefix}{Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }
    //Проверка пароля хеш. StringComparison.Ordinal - режим сравнения строк по числовым значениям символов, с учётом регистра и без учёта языковых и региональных правил.
    public static bool IsHash(string value) => value.StartsWith(Prefix, StringComparison.Ordinal);

    //Передаем пароль введенный при авторизации и результат метода hash
    public static bool Verify(string password, string stored)
    {
        if (!IsHash(stored)) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations)|| iterations < 100_000 || iterations > 2_000_000) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length != 16 || expected.Length != 32) return false;
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}
