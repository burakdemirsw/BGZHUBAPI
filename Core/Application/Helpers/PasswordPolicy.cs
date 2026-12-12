using System.Linq;

namespace Application.Helpers;

/// <summary>
/// Şirkete kullanıcı ekleme ve yöneticinin şifre sıfırlamasında uygulanan şifre kuralı (tek yer):
/// <see cref="MinLength"/>–<see cref="MaxLength"/> karakter; en az bir büyük harf, bir küçük harf ve bir rakam.
/// Destek Alanı'ndaki kuralla aynıdır (oradan aktarılan kullanıcıların şifreleri bu kuralla açıldı). Client'taki
/// karşılığı: src/app/utils/password-policy.ts (kural birlikte güncellenir).
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static bool IsValid(string? password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= MinLength
        && password.Length <= MaxLength
        && password.Any(char.IsUpper)
        && password.Any(char.IsLower)
        && password.Any(char.IsDigit);
}
