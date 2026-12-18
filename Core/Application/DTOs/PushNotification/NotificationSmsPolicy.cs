#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Application.DTOs.PushNotification;

/// <summary>Bildirimlerin SMS olarak gitmesinin kuralları: terminaller, metnin uzunluğu.</summary>
public static class NotificationSmsPolicy
{
    /// <summary>SMS metninin en çok uzunluğu (yaklaşık iki SMS boyu); uzun metin kısaltılır.</summary>
    public const int MaxLength = 300;

    /// <summary>SMS terminallerinin (NetGSM, Telsam) eklenti kategorisi: veritabanında "santral" (dbo.ExtensionCategories.Code).</summary>
    public const string TerminalCategoryCode = "santral";

    /// <summary>SMS gönderebilen terminaller (dbo.ExtensionDefinitions.Code, küçük harf); <c>ISmsSenderService</c> bunları tanır.</summary>
    public static readonly IReadOnlySet<string> TerminalCodes = new HashSet<string>(["netgsm", "telsam"], StringComparer.Ordinal);

    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kodlar veritabanında serbest yazılır ("NetGSM"); karşılaştırma bu biçimle yapılır.</summary>
    public static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToLower(TurkishCulture);

    public static bool IsTerminal(string? code) => TerminalCodes.Contains(NormalizeCode(code));

    /// <summary>SMS'in metni: uygulamanın adı ve haber; satır sonları tek satıra indirilir.</summary>
    public static string BuildText(string? appName, PushNotificationMessage message)
    {
        var news = message.SmsBody
                   ?? (string.IsNullOrWhiteSpace(message.Body) ? message.Title : $"{message.Title} - {message.Body}");
        var text = string.IsNullOrWhiteSpace(appName) ? news : $"{appName}: {news}";
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= MaxLength ? text : text[..(MaxLength - 1)].TrimEnd() + "…";
    }
}

/// <summary>Bildirim SMS'lerinin ayarları (appsettings "NotificationSms").</summary>
public sealed class NotificationSmsOptions
{
    public const string SectionName = "NotificationSms";

    /// <summary>
    /// Bir şirkete 24 saatte gönderilen en çok bildirim SMS'i (bütün uygulamalar). SMS'in ücretini şirketin SMS firması alır: yoğun bir
    /// günde fatura şişmesin. Dolunca SMS gitmez, bildirim ve mail yine gider.
    /// </summary>
    public int DailyLimit { get; set; } = 50;
}
