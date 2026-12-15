using System;

namespace OrderTracking.Application.DTOs.OrderShipment;

/// <summary>
/// Siparişi (iade talebinden bağımsız) kargo firmasına bildirme isteği. Sipariş sağlayıcı
/// (<paramref name="ExtensionId"/>) + sipariş numarasıyla bulunur; alıcı adresi ve kapıda ödeme
/// bilgisi istekle gelmez, sağlayıcıdan okunur.
/// <paramref name="CargoExtensionId"/> boşsa şirketin kargo tanımındaki ilk aktif firma kullanılır;
/// paket ölçüleri boşsa tek koli / 1 desi / 1 kg varsayılır.
/// </summary>
public sealed record CreateWmsOrderShipmentRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    Guid? CargoExtensionId = null,
    int? PieceCount = null,
    int? Desi = null,
    int? Kg = null);
