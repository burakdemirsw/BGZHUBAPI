using System;

namespace CartReminder.Application.DTOs;

/// <summary>Hatırlatmaların gönderildiği saat aralığı (yerel saat). Başlangıç dahil, bitiş dahil değildir.</summary>
public sealed record CartReminderSendHours(TimeOnly Start, TimeOnly End)
{
    public bool IsOpen(DateTime localTime)
    {
        var time = TimeOnly.FromDateTime(localTime);
        return time >= Start && time < End;
    }

    /// <summary>Verilen an aralıktaysa kendisi, değilse aralığın bir sonraki açılışı.</summary>
    public DateTime NextOpening(DateTime localTime)
    {
        if (IsOpen(localTime))
            return localTime;

        var day = TimeOnly.FromDateTime(localTime) < Start ? localTime.Date : localTime.Date.AddDays(1);
        return day.Add(Start.ToTimeSpan());
    }
}

/// <summary>Hatırlatma gönderilecek şirket: site ve SMS terminali şirkette açık.</summary>
public sealed record CartReminderTarget(
    Guid CompanyId,
    Guid SourceCompanyExtensionId,
    string SourceProviderCode,
    string SmsProviderCode,
    DateTime? ActivatedDate,
    int DelayMinutes,
    CartReminderSendHours SendHours,
    bool RequiresSmsPermission,
    decimal MinimumOrderAmount,
    int PhoneCooldownDays,
    string Template,
    string VoucherTemplate,
    string? StoreUrl);

/// <summary>
/// Zamanlanmış işin ayarları (dbo.BackgroundJobSettingDefinitions; değer girilmediyse buradaki varsayılanlar).
/// </summary>
public sealed class CartReminderJobOptions
{
    /// <summary>Reddedilen SMS en fazla bu kadar denenir.</summary>
    public int MaxTryCount { get; set; } = 3;

    /// <summary>Reddedilen SMS'in yeniden denenmesi için beklenen süre (dk).</summary>
    public int RetryDelayMinutes { get; set; } = 10;

    /// <summary>Site ya da API bir süre çalışmadıysa, zamanı bu kadar saatten çok geçmiş siparişe hatırlatma gitmez.</summary>
    public int CatchUpHours { get; set; } = 24;

    /// <summary>Bir turda bir şirkete gönderilecek en fazla SMS; kalanı sonraki tura kalır.</summary>
    public int MaxMessagesPerRun { get; set; } = 200;
}
