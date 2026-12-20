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

    /// <summary>
    /// Mağazanın aktarım yöntemi (isteklerdeki <c>Mode</c>; WmsSyncStates.TransferModeCode). Açık aktarımın tek yoludur: biri seçiliyken
    /// ötekiler çalışmaz.
    /// </summary>
    public static class WmsTransferModes
    {
        /// <summary>Arka plan servisi mağazayı kısa aralıklarla tarar.</summary>
        public const string Scheduled = "scheduled";

        /// <summary>Site değişikliği bildirir, yalnız bildirilen kayıt alınır. Açılınca ilk aktarım bir kez yapılır.</summary>
        public const string Webhook = "webhook";

        /// <summary>Yalnız "Şimdi aktar" ile aktarılır.</summary>
        public const string Manual = "manual";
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

        /// <summary>Açık; yöntem webhook ya da manuel, tarama istenmedi (bildirim ya da "Şimdi aktar" bekleniyor).</summary>
        public const string Ready = "ready";

        public const string Succeeded = "succeeded";
        public const string Failed = "failed";
    }

    /// <summary>RAFTAKİP → Ayarlar: şirketin mağazalarından ürün ve sipariş aktarımı.</summary>
    /// <param name="IsItemServiceRunning">Ürün aktarım servisi platformda açık mı; kapalıysa açık mağazalar da beklemededir.</param>
    /// <param name="IsOrderServiceRunning">Sipariş aktarım servisi platformda açık mı.</param>
    /// <param name="OrderLookbackDays">Yeni açılan mağazada geriye dönük kaç günün siparişi gelir.</param>
    public sealed record WmsTransferOverview(
        bool IsItemServiceRunning,
        bool IsOrderServiceRunning,
        int OrderLookbackDays,
        int ItemCount,
        int BarcodeCount,
        int OrderCount,
        List<WmsTransferStore> Stores);

    /// <param name="IsReady">Eklentinin bağlantı testi geçti mi; geçmediyse veri çekilemez.</param>
    /// <param name="Items">Ürün aktarımı; ürün kartı yalnız e-ticaret sitesinden gelir, pazaryerinde <c>null</c>.</param>
    /// <param name="Orders">Sipariş aktarımı; siparişi çekilemeyen mağazada <c>null</c>.</param>
    public sealed record WmsTransferStore(
        Guid CompanyExtensionId,
        string ProviderCode,
        string Name,
        string? LogoUrl,
        bool IsReady,
        WmsTransferState? Items,
        WmsTransferState? Orders);

    /// <param name="Mode"><see cref="WmsTransferModes"/>; kapalıyken de son seçilen yöntem döner.</param>
    /// <param name="SupportsWebhook">Site bu aktarım için bildirim (webhook) gönderebiliyor mu; göndermiyorsa Webhook seçilemez.</param>
    /// <param name="Status"><see cref="WmsTransferStatuses"/></param>
    /// <param name="LastRunDate">Son tarama (UTC).</param>
    /// <param name="ProcessedCount">İlk aktarımda şimdiye kadar okunan ürün.</param>
    public sealed record WmsTransferState(
        bool IsEnabled,
        string Mode,
        bool SupportsWebhook,
        string Status,
        DateTime? LastRunDate,
        int? ProcessedCount,
        string? ErrorMessage);

    public sealed record WmsTransferOverviewRequest(Guid CompanyId);

    /// <param name="Kind"><see cref="WmsTransferKinds"/></param>
    /// <param name="Mode"><see cref="WmsTransferModes"/>; boşsa mağazanın son seçilen yöntemi (ilk açılışta arka plan servisi).</param>
    public sealed record UpdateWmsStoreTransferRequest(Guid CompanyId, Guid CompanyExtensionId, string Kind, bool IsEnabled, string? Mode = null);

    /// <param name="Kind"><see cref="WmsTransferKinds"/></param>
    public sealed record RunWmsTransferRequest(Guid CompanyId, Guid CompanyExtensionId, string Kind);
}
