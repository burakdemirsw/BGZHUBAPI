using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsTemplates — şirketin bir e-ticaret sitesinde bir sipariş durumu için yazdığı SMS metni. Satır yoksa ya da
/// pasifse o durumda SMS gitmez. Metinler siteye bağlıdır: ayarda başka site seçilirse o sitenin metinleri kullanılır.
/// Tekillik: (SourceCompanyExtensionId, ProviderStatusCode).
/// </summary>
public class OrderSmsTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — metnin ait olduğu e-ticaret sitesi.</summary>
    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>dbo.OrderSmsProviderStatuses.StatusCode (sitenin sağlayıcısındaki durum).</summary>
    public string ProviderStatusCode { get; set; } = string.Empty;

    /// <summary>Yer tutuculu metin, ör. "{OrderNumber} numaralı siparişiniz kargoya verildi".</summary>
    public string Template { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public Guid? CreatedUserId { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
