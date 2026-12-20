using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.ItemTransfer
{
    /// <summary>Ürün Aktarımları ekranının mağaza listesi ve özet kutuları.</summary>
    public sealed record WmsItemTransferSummaryRequest(Guid CompanyId);

    /// <param name="Stores">Ürün kartı aktarılabilen siteler (Ticimax, ikas, Shopify) ve aktarımlarının son durumu.</param>
    public sealed record WmsItemTransferSummary(List<WmsItemTransferStore> Stores);

    /// <param name="SourceProvider">Sağlayıcı kodu (ticimax, ikas, shopify); listelerin mağaza süzgeci bu değerle çalışır.</param>
    /// <param name="Name">Mağazanın adı.</param>
    /// <param name="LogoUrl">Sitenin logosu.</param>
    /// <param name="IsEnabled">Şirket RAFTAKİP → Ayarlar'da ürün aktarımını açtı mı.</param>
    /// <param name="Mode">Aktarım yöntemi (<c>WmsTransferModes</c>: scheduled, webhook, manual).</param>
    /// <param name="IsFirstTransferDone">Bütün ürünlerin ilk aktarımı bitti mi.</param>
    /// <param name="LastRunDate">Son tarama (UTC); ürün okunmasa da yazılır.</param>
    /// <param name="LastRunStatus"><c>WmsSyncRunStatus</c>: 1 başarılı, 2 hata.</param>
    /// <param name="ErrorMessage">Son tarama hata verdiyse nedeni.</param>
    public sealed record WmsItemTransferStore(
        string SourceProvider,
        string Name,
        string? LogoUrl,
        bool IsEnabled,
        string Mode,
        bool IsFirstTransferDone,
        DateTime? LastRunDate,
        byte? LastRunStatus,
        string? ErrorMessage);

    /// <summary>Ürünlerin son aktarımı. Verilmeyen süzgeç uygulanmaz; tarih son denemeye bakar (UTC, bitiş hariç).</summary>
    /// <param name="CompanyId">Şirket.</param>
    /// <param name="SourceProvider">Sağlayıcı kodu.</param>
    /// <param name="StatusCode"><c>WmsItemTransferStatus</c>: 1 aktarıldı, 2 uyarıyla aktarıldı, 3 aktarılamadı.</param>
    /// <param name="StartDate">Son denemenin en erken anı (UTC).</param>
    /// <param name="EndDate">Son denemenin üst sınırı (UTC, hariç).</param>
    /// <param name="Search">Ürün kodu, adı ya da sitedeki ürün anahtarında geçen metin.</param>
    /// <param name="Page">1 tabanlı sayfa.</param>
    /// <param name="PageSize">Sayfadaki satır (en çok 100).</param>
    public sealed record WmsItemTransferQuery(
        Guid CompanyId,
        string? SourceProvider = null,
        byte? StatusCode = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? Search = null,
        int Page = 1,
        int PageSize = 20);

    /// <param name="Page">1 tabanlı sayfa.</param>
    /// <param name="PageSize">Sayfadaki satır.</param>
    /// <param name="TotalCount">Süzgeçlere uyan ürün.</param>
    /// <param name="Counts">Durum süzgeci dışındaki süzgeçlerle ürünlerin duruma göre sayısı.</param>
    /// <param name="Items">Sayfadaki ürünler, son denemesi yeni olan önce.</param>
    public sealed record WmsItemTransferPage(
        int Page,
        int PageSize,
        int TotalCount,
        WmsItemTransferCounts Counts,
        List<WmsItemTransferResponse> Items);

    public sealed record WmsItemTransferCounts(int Succeeded, int Warning, int Failed);

    /// <summary>Bir ürün kartının son aktarımı.</summary>
    /// <param name="Id">Satır.</param>
    /// <param name="SourceProvider">Sağlayıcı kodu.</param>
    /// <param name="ExternalProductId">Sitedeki ürün anahtarı.</param>
    /// <param name="ItemCode">WMS'teki ürün kodu; kart okunamadıysa <c>null</c>.</param>
    /// <param name="ItemId">WMS'teki ürün; aktarılamayan ve hiç açılmamış üründe <c>null</c>.</param>
    /// <param name="ProductName">Sitedeki ürün adı.</param>
    /// <param name="StatusCode"><c>WmsItemTransferStatus</c>.</param>
    /// <param name="Message">Uyarılar ya da aktarılamama nedeni.</param>
    /// <param name="IsCreated">Son aktarım ürünü WMS'te yeni açtı.</param>
    /// <param name="VariantCount">Karttaki renk / beden.</param>
    /// <param name="CreatedVariantCount">Son aktarımda yeni açılan renk / beden.</param>
    /// <param name="CreatedBarcodeCount">Son aktarımda yeni açılan barkod.</param>
    /// <param name="AttemptCount">Toplam deneme.</param>
    /// <param name="FailCount">Art arda aktarılamadığı deneme.</param>
    /// <param name="LastAttemptDate">Son deneme (UTC).</param>
    /// <param name="LastSuccessDate">Son başarılı aktarım (UTC).</param>
    public sealed record WmsItemTransferResponse(
        Guid Id,
        string SourceProvider,
        string ExternalProductId,
        string? ItemCode,
        Guid? ItemId,
        string? ProductName,
        byte StatusCode,
        string? Message,
        bool IsCreated,
        int VariantCount,
        int CreatedVariantCount,
        int CreatedBarcodeCount,
        int AttemptCount,
        int FailCount,
        DateTime LastAttemptDate,
        DateTime? LastSuccessDate);

    /// <summary>Aktarım servisinin çalışmaları. Tarih çalışmanın başlangıcına bakar (UTC, bitiş hariç).</summary>
    /// <param name="CompanyId">Şirket.</param>
    /// <param name="SourceProvider">Sağlayıcı kodu.</param>
    /// <param name="StatusCode"><c>WmsItemTransferRunStatus</c>: 1 başarılı, 2 bazı ürünler aktarılamadı, 3 başarısız.</param>
    /// <param name="StartDate">Başlangıcın en erken anı (UTC).</param>
    /// <param name="EndDate">Başlangıcın üst sınırı (UTC, hariç).</param>
    /// <param name="Page">1 tabanlı sayfa.</param>
    /// <param name="PageSize">Sayfadaki satır (en çok 100).</param>
    public sealed record WmsItemTransferRunQuery(
        Guid CompanyId,
        string? SourceProvider = null,
        byte? StatusCode = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        int Page = 1,
        int PageSize = 20);

    public sealed record WmsItemTransferRunPage(int Page, int PageSize, int TotalCount, List<WmsItemTransferRunResponse> Items);

    /// <summary>Aktarım servisinin bir mağaza çalışması.</summary>
    /// <param name="Id">Satır.</param>
    /// <param name="SourceProvider">Sağlayıcı kodu.</param>
    /// <param name="RunTypeCode"><c>WmsItemTransferRunType</c>: 1 ilk aktarım, 2 yeni ve değişen ürünler.</param>
    /// <param name="StartedDate">Başlangıç (UTC).</param>
    /// <param name="FinishedDate">Bitiş (UTC).</param>
    /// <param name="FetchedCount">Siteden okunan ürün.</param>
    /// <param name="CreatedCount">WMS'te yeni açılan ürün.</param>
    /// <param name="UpdatedCount">Güncellenen ürün.</param>
    /// <param name="WarningCount">Uyarıyla aktarılan ürün.</param>
    /// <param name="FailedCount">Aktarılamayan ürün.</param>
    /// <param name="StatusCode"><c>WmsItemTransferRunStatus</c>.</param>
    /// <param name="ErrorMessage">Hata ya da aktarılamama nedenleri.</param>
    public sealed record WmsItemTransferRunResponse(
        Guid Id,
        string SourceProvider,
        byte RunTypeCode,
        DateTime StartedDate,
        DateTime FinishedDate,
        int FetchedCount,
        int CreatedCount,
        int UpdatedCount,
        int WarningCount,
        int FailedCount,
        byte StatusCode,
        string? ErrorMessage);
}
