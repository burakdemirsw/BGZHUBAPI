using System.Linq;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>Hatırlatmanın gideceği cep telefonu: doğrulama, tek biçim (ülke kodsuz 10 hane) ve panelde maskeleme.</summary>
internal static class CartReminderPhoneNumber
{
    /// <summary>
    /// "+90 532 123 45 67", "0532 123 45 67", "5321234567" → "5321234567". Türkiye cep numarası (5 ile başlayan 10 hane) değilse
    /// null döner; sabit hatta SMS gönderilmez.
    /// </summary>
    public static string? Normalize(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

        if (digits.Length == 12 && digits.StartsWith("90"))
            digits = digits[2..];

        if (digits.Length == 11 && digits.StartsWith('0'))
            digits = digits[1..];

        return digits.Length == 10 && digits[0] == '5' ? digits : null;
    }

    /// <summary>"5321234567" → "0532 *** ** 67".</summary>
    public static string? Mask(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        return phone.Length == 10 ? $"0{phone[..3]} *** ** {phone[8..]}" : "***";
    }
}
