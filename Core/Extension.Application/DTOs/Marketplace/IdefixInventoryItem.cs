namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix stok ve fiyat gönderim kalemi. Yalnızca barkod zorunludur; boş bırakılan alanlar gönderilmez.
/// </summary>
/// <param name="Barcode">Kataloğa eklenmiş onaylı ürünün barkodu.</param>
/// <param name="Price">İdefix satış fiyatı.</param>
/// <param name="ComparePrice">Tavsiye edilen satış fiyatı; fiyat gönderilip bu alan boş bırakılırsa 0 gönderilir.</param>
/// <param name="InventoryQuantity">Satılabilir stok adedi.</param>
/// <param name="MaximumPurchasableQuantity">Tek siparişte alınabilecek en fazla adet.</param>
/// <param name="DeliveryDuration">Kargoya verilme süresi (gün).</param>
/// <param name="DeliveryType">regular veya same_day_shipping.</param>
/// <param name="IsZoneSale">Bölgesel satış yapılıp yapılmadığı.</param>
public sealed record IdefixInventoryItem(
    string? Barcode = null,
    decimal? Price = null,
    decimal? ComparePrice = null,
    int? InventoryQuantity = null,
    int? MaximumPurchasableQuantity = null,
    int? DeliveryDuration = null,
    string? DeliveryType = null,
    bool? IsZoneSale = null);
