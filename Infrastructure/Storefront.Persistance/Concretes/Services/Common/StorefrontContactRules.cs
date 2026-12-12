using System;
using System.Linq;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Sohbette girilen iletişim bilgilerinin doğrulanması ve okunur biçime çevrilmesi.</summary>
internal static class StorefrontContactRules
{
    /// <summary>
    /// Türkiye cep telefonunu 5XXXXXXXXX biçimine çevirir ("+90 532 123 45 67", "0532..." kabul edilir);
    /// cep telefonu değilse STOREFRONT_116 fırlatır.
    /// </summary>
    public static string NormalizeMobile(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.StartsWith("90", StringComparison.Ordinal) && digits.Length == 12)
            digits = digits[2..];
        if (digits.StartsWith('0') && digits.Length == 11)
            digits = digits[1..];

        return digits.Length == 10 && digits[0] == '5' ? digits : throw StorefrontErrors.PhoneInvalid;
    }

    /// <summary>5321234567 → "0532 123 45 67".</summary>
    public static string FormatMobile(string normalized)
        => normalized.Length == 10
            ? $"0{normalized[..3]} {normalized[3..6]} {normalized[6..8]} {normalized[8..]}"
            : normalized;

    /// <summary>5321234567 → "0532 *** ** 67".</summary>
    public static string MaskMobile(string normalized)
        => normalized.Length == 10 ? $"0{normalized[..3]} *** ** {normalized[8..]}" : "***";

    /// <summary>E-postayı küçük harfe çevirir ve doğrular; geçersizse STOREFRONT_117.</summary>
    public static string NormalizeEmail(string? value)
    {
        var email = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (email.Length == 0)
            throw StorefrontErrors.FieldRequired("E-posta");
        if (email.Length > 150 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || !parsed.Host.Contains('.'))
            throw StorefrontErrors.EmailInvalid;

        return email;
    }

    /// <summary>Zorunlu metin alanı: kırpılır, boşsa ya da uzunsa hata.</summary>
    public static string Required(string? value, string field, int maxLength)
    {
        var text = Collapse(value);
        if (text.Length == 0)
            throw StorefrontErrors.FieldRequired(field);
        if (text.Length > maxLength)
            throw StorefrontErrors.FieldTooLong(field, maxLength);
        return text;
    }

    /// <summary>İsteğe bağlı metin alanı: boşsa null.</summary>
    public static string? Optional(string? value, string field, int maxLength)
    {
        var text = Collapse(value);
        if (text.Length == 0)
            return null;
        if (text.Length > maxLength)
            throw StorefrontErrors.FieldTooLong(field, maxLength);
        return text;
    }

    /// <summary>Metnin SHA-256 özeti (küçük harf hex).</summary>
    public static string Hash(string value)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Baştaki / sondaki ve tekrarlanan boşlukları atar.</summary>
    private static string Collapse(string? value)
        => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
