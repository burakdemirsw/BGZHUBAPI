using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsChannelSettings — şirketin bir e-ticaret sitesindeki sipariş kaynağı için SMS kararı. Satır, kaynak bir
/// siparişte ilk görüldüğünde kendiliğinden ya da panelden karar verilince açılır. Tekillik:
/// (SourceCompanyExtensionId, ChannelKey).
/// </summary>
public class OrderSmsChannelSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — kaynağın ait olduğu e-ticaret sitesi.</summary>
    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>Kaynağın karşılaştırma anahtarı; bilinen kaynakta <see cref="OrderSmsProviderChannel.ChannelKey"/>.</summary>
    public string ChannelKey { get; set; } = string.Empty;

    /// <summary>Kaynağın sitede yazdığı ad; bilinen kaynakta panel <see cref="OrderSmsProviderChannel.ChannelName"/>'i gösterir.</summary>
    public string ChannelName { get; set; } = string.Empty;

    /// <summary>Şirketin kararı; null ise verilmedi ve varsayılan geçerlidir (bilinmeyen kaynakta kapalı).</summary>
    public bool? IsSmsEnabled { get; set; }

    /// <summary>Bu kaynaktan bir siparişin en son değerlendirildiği an (UTC).</summary>
    public DateTime? LastSeenDate { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
