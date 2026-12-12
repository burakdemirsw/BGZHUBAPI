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
    /// Uygulamanın son açıldığı an (UTC). İlk tarama buradan başlar: açılmadan önceki siparişlere toplu SMS gitmez.
    /// </summary>
    public DateTime? ActivatedDate { get; set; }

    /// <summary>
    /// Geriye bakma süresi (saat): son bu kadar süre içinde durumu değişen siparişlere SMS gider. Tarama penceresi ve
    /// Ticimax bildiriminin (webhook) işlenmesi bundan eskiye gitmez.
    /// </summary>
    public int LookbackHours { get; set; } = Constants.OrderSmsCodes.Lookback.DefaultHours;

    /// <summary>Ticimax bildiriminin (webhook) kullanıcı adı; şirketi bulur, bütün şirketlerde tekildir.</summary>
    public string? WebhookUserName { get; set; }

    /// <summary>Ticimax bildiriminin şifresinin SHA-256 özeti (şifre düz metin saklanmaz, yalnız oluşturulunca gösterilir).</summary>
    public string? WebhookPasswordHash { get; set; }

    public Guid? CreatedUserId { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
