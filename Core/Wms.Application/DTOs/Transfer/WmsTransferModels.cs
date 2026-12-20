using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Transfer
{
    /// <summary>Mağazadan aktarılan veri (isteklerdeki <c>Kind</c>).</summary>
    public static class WmsTransferKinds
    {
        public const string Items = "items";
        public const string Orders = "orders";
    }

    /// <summary>Mağazanın bir aktarımının ekranda gösterilen durumu.</summary>
    public static class WmsTransferStatuses
    {
        /// <summary>Şirket açmadı ya da kapattı.</summary>
        public const string Off = "off";

        /// <summary>Açık; sıradaki taramada çalışacak.</summary>
        public const string Waiting = "waiting";

        /// <summary>Bütün ürünlerin ilk aktarımı sürüyor (<c>ProcessedCount</c> kadarı okundu).</summary>
        public const string FirstTransfer = "first-transfer";

        public const string Succeeded = "succeeded";
        public const string Failed = "failed";
    }

    /// <summary>RAFTAKİP → Ayarlar: şirketin mağazalarından ürün ve sipariş aktarımı.</summary>
    /// <param name="IsItemServiceRunning">Ürün aktarım servisi platformda açık mı; kapalıysa açık mağazalar da beklemededir.</param>
    /// <param name="IsOrderServiceRunning">Sipariş aktarım servisi platformda açık mı.</param>
    /// <param name="IsOrderNoticeEnabled">Sipariş, sitenin bildirimi gelince hemen alınsın mı.</param>
    /// <param name="OrderLookbackDays">Yeni açılan mağazada geriye dönük kaç günün siparişi gelir.</param>
    public sealed record WmsTransferOverview(
        bool IsItemServiceRunning,
        bool IsOrderServiceRunning,
        bool IsOrderNoticeEnabled,
        int OrderLookbackDays,
        int ItemCount,
        int BarcodeCount,
        int OrderCount,
        List<WmsTransferStore> Stores);

    /// <param name="IsReady">Eklentinin bağlantı testi geçti mi; geçmediyse veri çekilemez.</param>
    /// <param name="SupportsOrderNotice">Kanal sipariş bildirimi gönderebiliyor mu.</param>
    /// <param name="Items">Ürün aktarımı; ürün kartı yalnız e-ticaret sitesinden gelir, pazaryerinde <c>null</c>.</param>
    /// <param name="Orders">Sipariş aktarımı; siparişi çekilemeyen mağazada <c>null</c>.</param>
    public sealed record WmsTransferStore(
        Guid CompanyExtensionId,
        string ProviderCode,
        string Name,
        string? LogoUrl,
        bool IsReady,
        bool SupportsOrderNotice,
        WmsTransferState? Items,
        WmsTransferState? Orders);

    /// <param name="Status"><see cref="WmsTransferStatuses"/></param>
    /// <param name="LastRunDate">Son tarama (UTC).</param>
    /// <param name="ProcessedCount">İlk aktarımda şimdiye kadar okunan ürün.</param>
    public sealed record WmsTransferState(
        bool IsEnabled,
        string Status,
        DateTime? LastRunDate,
        int? ProcessedCount,
        string? ErrorMessage);

    public sealed record WmsTransferOverviewRequest(Guid CompanyId);

    /// <param name="Kind"><see cref="WmsTransferKinds"/></param>
    public sealed record UpdateWmsStoreTransferRequest(Guid CompanyId, Guid CompanyExtensionId, string Kind, bool IsEnabled);

    public sealed record UpdateWmsOrderNoticeRequest(Guid CompanyId, bool IsEnabled);

    /// <param name="Kind"><see cref="WmsTransferKinds"/></param>
    public sealed record RunWmsTransferRequest(Guid CompanyId, Guid CompanyExtensionId, string Kind);
}
