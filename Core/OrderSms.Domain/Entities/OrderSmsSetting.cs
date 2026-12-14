using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsSettings — şirket başına tek satır: uygulama açık mı, siparişler hangi e-ticaret eklentisinden okunur,
/// SMS hangi terminalden (Telsam, NetGSM) gider.
/// </summary>
public class OrderSmsSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — siparişlerin okunduğu e-ticaret sitesi (website kategorisi).</summary>
    public Guid? SourceCompanyExtensionId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — SMS terminali (santral kategorisi).</summary>
    public Guid? SmsCompanyExtensionId { get; set; }

    /// <summary>
    /// Uygulamanın son açıldığı an (UTC). Gönderim buradan başlar: açılmadan önceki bildirimlere ve siparişlere SMS gitmez.
    /// </summary>
    public DateTime? ActivatedDate { get; set; }

    /// <summary>
    /// Geriye bakma süresi (saat): son bu kadar süre içinde durumu değişen siparişlere SMS gider. Ticimax bildiriminin
    /// (webhook) işlenmesi ve elle tarama penceresi bundan eskiye gitmez.
    /// </summary>
    public int LookbackHours { get; set; } = Constants.OrderSmsCodes.Lookback.DefaultHours;

    /// <summary>
    /// Sessiz saatler açık mı. Açıkken <see cref="QuietHoursStart"/> ile <see cref="QuietHoursEnd"/> arasında kendiliğinden
    /// SMS gitmez; kayıt bekletilir (<c>Held</c>) ve saat bitince gönderilir.
    /// </summary>
    public bool IsQuietHoursEnabled { get; set; }

    /// <summary>Türkiye saati. Bitişten büyükse sessiz saat gece yarısını geçer.</summary>
    public TimeOnly QuietHoursStart { get; set; } = Constants.OrderSmsCodes.QuietHours.DefaultStart;

    /// <summary>Türkiye saati; bu dakikadan itibaren SMS gider.</summary>
    public TimeOnly QuietHoursEnd { get; set; } = Constants.OrderSmsCodes.QuietHours.DefaultEnd;

    public Guid? CreatedUserId { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
