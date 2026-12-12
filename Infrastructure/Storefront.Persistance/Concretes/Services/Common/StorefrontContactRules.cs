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
    /// <summary>Müşteri kaydındaki ad ve soyad alanlarının her biri.</summary>
    public const int MaxNamePartLength = 100;
    private const int MaxFullNameLength = 200;

    /// <summary>
    /// Türkiye cep telefonunu 5XXXXXXXXX biçimine çevirir ("+90 532 123 45 67", "0532..." kabul edilir);
    /// cep telefonu değilse STOREFRONT_116 fırlatır.
    /// </summary>
    public static string NormalizeMobile(string? value)
        => TryNormalizeMobile(value) ?? throw StorefrontErrors.PhoneInvalid;

    /// <summary>Cep telefonunu 5XXXXXXXXX biçimine çevirir; cep telefonu değilse null (siteden okunan numaralar için).</summary>
    public static string? TryNormalizeMobile(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.StartsWith("90", StringComparison.Ordinal) && digits.Length == 12)
            digits = digits[2..];
        if (digits.StartsWith('0') && digits.Length == 11)
            digits = digits[1..];

        return digits.Length == 10 && digits[0] == '5' ? digits : null;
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
        if (string.IsNullOrWhiteSpace(value))
            throw StorefrontErrors.FieldRequired("E-posta");
        return TryNormalizeEmail(value) ?? throw StorefrontErrors.EmailInvalid;
    }

    /// <summary>E-postayı küçük harfe çevirir; boşsa ya da geçersizse null (siteden okunan adresler için).</summary>
    public static string? TryNormalizeEmail(string? value)
    {
        var email = value?.Trim().ToLowerInvariant() ?? string.Empty;
        return email.Length is > 0 and <= 150 && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && parsed.Host.Contains('.')
            ? email
            : null;
    }

    /// <summary>Siteden okunan metni kırpar; boşsa ya da uzunsa null.</summary>
    public static string? Clean(string? value, int maxLength)
    {
        var text = Collapse(value);
        return text.Length > 0 && text.Length <= maxLength ? text : null;
    }

    /// <summary>"Ayşe Nur Yılmaz" → ("Ayşe Nur", "Yılmaz"); tek kelimeyse ya da boşsa null.</summary>
    public static (string FirstName, string LastName)? SplitName(string? fullName, int maxLength)
    {
        var text = Collapse(fullName);
        var space = text.LastIndexOf(' ');
        return space > 0 && space <= maxLength && text.Length - space - 1 <= maxLength
            ? (text[..space], text[(space + 1)..])
            : null;
    }

    /// <summary>Tek kutuda yazılan ad soyad: boşsa null, ad ve soyad birlikte yazılmadıysa STOREFRONT_139.</summary>
    public static string? OptionalFullName(string? value)
    {
        var text = Collapse(value);
        if (text.Length == 0)
            return null;
        if (text.Length > MaxFullNameLength)
            throw StorefrontErrors.FieldTooLong("Ad Soyad", MaxFullNameLength);
        return SplitName(text, MaxNamePartLength) is null ? throw StorefrontErrors.VisitorNameInvalid : text;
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
    public static string Collapse(string? value)
        => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
