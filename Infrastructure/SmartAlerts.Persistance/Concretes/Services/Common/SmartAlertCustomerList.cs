using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>
/// Otomasyonun müşteri listesi: siparişin müşterisini telefonundan (son 10 hane; ülke kodu, baştaki 0 ve boşluklar fark etmez) ya
/// da e-postasından (büyük / küçük harf fark etmez) tanır. Ad soyad eşleşmede kullanılmaz: adaşlar yanlış uyarı verir.
/// </summary>
internal sealed class SmartAlertCustomerList
{
    /// <summary>Telefonun karşılaştırılan son haneleri; daha kısa (ya da yıldızla gizlenmiş) numara eşleşmez.</summary>
    private const int PhoneDigits = 10;

    public static readonly SmartAlertCustomerList Empty = new([]);

    private readonly Dictionary<string, SmartAlertBlacklistCustomer> _phones = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SmartAlertBlacklistCustomer> _emails = new(StringComparer.Ordinal);

    public SmartAlertCustomerList(IEnumerable<SmartAlertBlacklistCustomer> customers)
    {
        // Aynı numara iki kayıtta varsa ilki geçer.
        foreach (var customer in customers)
        {
            if (PhoneKey(customer.Phone) is { } phone)
                _phones.TryAdd(phone, customer);
            if (EmailKey(customer.Email) is { } email)
                _emails.TryAdd(email, customer);
        }
    }

    /// <summary>Siparişteki telefonlardan ya da e-postalardan biri listedeyse müşterinin kaydı; değilse null.</summary>
    public SmartAlertBlacklistCustomer? Match(IEnumerable<string?> phones, IEnumerable<string?> emails)
    {
        foreach (var key in phones.Select(PhoneKey).OfType<string>())
        {
            if (_phones.TryGetValue(key, out var customer))
                return customer;
        }

        foreach (var key in emails.Select(EmailKey).OfType<string>())
        {
            if (_emails.TryGetValue(key, out var customer))
                return customer;
        }

        return null;
    }

    /// <summary>Telefonun karşılaştırılan hâli; en az 10 rakamı yoksa null.</summary>
    public static string? PhoneKey(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        return digits.Length >= PhoneDigits ? digits[^PhoneDigits..] : null;
    }

    /// <summary>E-postanın karşılaştırılan hâli; "@" ve alan adı yoksa null.</summary>
    public static string? EmailKey(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var value = email.Trim().ToLowerInvariant();
        var at = value.IndexOf('@');
        return at > 0 && at == value.LastIndexOf('@') && value.IndexOf('.', at) > at + 1 && !value.EndsWith('.') && !value.Any(char.IsWhiteSpace)
            ? value
            : null;
    }
}
