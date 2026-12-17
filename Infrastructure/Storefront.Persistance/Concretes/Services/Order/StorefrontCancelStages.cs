using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Order;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>Sipariş durumunun iptal açısından aşaması; kural bütün platformlarda aynıdır, durumları platform verir.</summary>
internal static class StorefrontCancelStages
{
    /// <summary>
    /// <paramref name="selectable"/>: iptal edilebilen durumlar; <paramref name="closed"/>: iptal edilmiş ya da iptali istenmiş
    /// siparişin durumları. Takip numarası yazılmış sipariş iptal edilemez: kargo gönderisi açılmış paketin durumu sitede henüz
    /// değişmemiş olabilir.
    /// </summary>
    public static StorefrontOrderCancelStage Resolve(
        string statusKey,
        bool hasTrackingNumber,
        IReadOnlyList<StorefrontCancelStatus> selectable,
        IReadOnlyDictionary<string, StorefrontOrderCancelStage> closed)
        => closed.TryGetValue(statusKey, out var stage) ? stage
            : !hasTrackingNumber && selectable.Any(s => s.Code == statusKey) ? StorefrontOrderCancelStage.Cancellable
            : StorefrontOrderCancelStage.NotCancellable;
}
