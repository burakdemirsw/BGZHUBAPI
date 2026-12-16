using System;
using Inbox.Application.DTOs;
using Inbox.Domain.Exceptions;

namespace Inbox.Persistance.Concretes.Services.Complaints;

/// <summary>Şikâyet ve tip metinlerinin okunması: panelden gelen geçersiz metin hata verir, AI'nın yazdığı sınıra kısaltılır.</summary>
internal static class InboxComplaintText
{
    /// <summary>Tip adı tek satıra indirilir (fazla boşluklar atılır).</summary>
    public static string ReadTypeName(string? value)
    {
        var name = SingleLine(value);
        return name.Length is > 0 and <= InboxComplaintLimits.TypeNameMax
            ? name
            : throw InboxErrors.ComplaintTextInvalid("Tip adı", InboxComplaintLimits.TypeNameMax);
    }

    /// <summary>Panelden yazılan açıklama; satır sonları korunur.</summary>
    public static string ReadDescription(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length is > 0 and <= InboxComplaintLimits.DescriptionMax
            ? text
            : throw InboxErrors.ComplaintTextInvalid("Açıklama", InboxComplaintLimits.DescriptionMax);
    }

    /// <summary>AI'nın yazdığı açıklama: tek satır, sınırı aşarsa kısaltılır; boşsa null.</summary>
    public static string? FitDescription(string? value)
    {
        var text = SingleLine(value);
        if (text.Length == 0)
            return null;
        return text.Length <= InboxComplaintLimits.DescriptionMax ? text : text[..(InboxComplaintLimits.DescriptionMax - 1)] + "…";
    }

    public static string SingleLine(string? value)
        => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
