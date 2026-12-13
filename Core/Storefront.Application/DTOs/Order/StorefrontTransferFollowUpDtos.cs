using System;

namespace Storefront.Application.DTOs.Order;

/// <summary>
/// Sitenin ödeme takibini ilgilendiren bildirimi. Sipariş kimliği / numarası yoksa üyenin (ExternalCustomerId) ödemesi beklenen
/// siparişlerine bakılır. IsTransferNotice: müşteri sitede "havaleyi yaptım" dedi; artık hatırlatılmaz.
/// </summary>
public sealed record StorefrontTransferNotice(
    Guid CompanyId,
    Guid CompanyExtensionId,
    string? ExternalOrderId,
    string? ExternalOrderNumber,
    string? ExternalCustomerId,
    bool IsTransferNotice);

/// <summary>Havale hatırlatmasının saatleri (Arka Plan Servisleri → işin ayarları). Ödeme onayı her saat bildirilir.</summary>
public sealed class StorefrontTransferFollowUpOptions
{
    /// <summary>Bu saatten önce hatırlatma gitmez (Türkiye saati).</summary>
    public int StartHour { get; set; } = 9;

    /// <summary>Bu saatten sonra hatırlatma gitmez (Türkiye saati).</summary>
    public int EndHour { get; set; } = 21;
}
