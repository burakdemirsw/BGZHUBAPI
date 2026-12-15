using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Application.Repositories;

/// <summary>Kanallardan okunan siparişlerin özeti (dbo.SmartAlertOrders, dbo.SmartAlertOrderLines).</summary>
public interface ISmartAlertOrderRepository
{
    /// <summary>Kanalın bir sayfalık siparişini yazar: yeni sipariş eklenir, var olanın durumu ve satırları güncellenir.</summary>
    Task SavePageAsync(Guid companyExtensionId, IReadOnlyList<SmartAlertOrder> orders, CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız bekleyen siparişleri listeleyen kanalda, son okumada görülmeyen bekleyen siparişleri kargoya verilmiş sayar.
    /// </summary>
    Task MarkMissingAsShippedAsync(Guid companyExtensionId, IReadOnlySet<string> seenOrderKeys, CancellationToken cancellationToken = default);

    Task DeleteOlderThanAsync(Guid companyId, DateTime orderDate, CancellationToken cancellationToken = default);

    /// <summary>Verilen andan sonra satılan adetler (iptaller hariç), sitedeki ürüne göre.</summary>
    Task<Dictionary<Guid, int>> GetSoldQuantitiesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Barkodların verilen andan sonraki satışı (iptaller hariç).</summary>
    Task<List<SmartAlertBarcodeSale>> GetBarcodeSalesAsync(Guid companyId, IReadOnlyCollection<string> barcodes, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kanalın kargoya verilme süresi verilen aralıkta dolan bekleyen siparişleri, en yakını önce. <paramref name="productIds"/>
    /// verilirse yalnız bu ürünlerden birini iptal edilmemiş bir satırında taşıyan siparişler, null ise hepsi; satırın ürünü sitedeki
    /// ürünle eşleşmediyse sipariş sayılmaz.
    /// </summary>
    Task<List<SmartAlertWaitingOrder>> GetWaitingOrdersAsync(
        Guid companyExtensionId, DateTime shipByFrom, DateTime shipByTo, IReadOnlyCollection<Guid>? productIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Kara listedeki müşterilerin verilen andan sonraki, kargoya verilmemiş ve iptal edilmemiş siparişleri (durumu bilinmeyenler
    /// dahil), yeniden eskiye.
    /// </summary>
    Task<List<SmartAlertBlacklistOrder>> GetBlacklistOrdersAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Kanalın son siparişinin zamanı (UTC); hiç sipariş yoksa null. İptal edilen siparişler de sayılır.</summary>
    Task<DateTime?> GetLastOrderDateAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Önceki <paramref name="days"/> günün her birinde, <paramref name="asOf"/> saatinde biten <paramref name="windowMinutes"/>
    /// dakikalık aralığa düşen siparişlerin toplam sayısı (bugünkü aralık sayılmaz).
    /// </summary>
    Task<int> CountOrdersInDailyWindowAsync(Guid companyExtensionId, DateTime asOf, int windowMinutes, int days, CancellationToken cancellationToken = default);

    Task<List<SmartAlertUnmatchedLine>> GetUnmatchedLinesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Sipariş satırlarını sitedeki ürünlere bağlar (satır → ürün).</summary>
    Task SetLineProductsAsync(IReadOnlyDictionary<Guid, Guid> productIdsByLineId, CancellationToken cancellationToken = default);
}
