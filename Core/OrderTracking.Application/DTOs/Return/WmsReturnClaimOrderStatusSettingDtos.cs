using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Bir e-ticaret sitesinin sipariş durumu ayarı: iade talebinin hangi adımında sitedeki sipariş hangi duruma geçer. Boş kod
/// o adımda durumun değişmediği anlamına gelir. Ayar hiç kaydedilmediyse kapalı döner, kodlar önerilen seçimdir.
/// </summary>
/// <param name="RequestedStatusCode">Siparişin iade edilebilir bütün ürünleri için talep açılınca.</param>
/// <param name="PartialRequestedStatusCode">Siparişin bir kısmı için talep açılınca.</param>
/// <param name="Statuses">Sitede seçilebilen durumlar; boşsa bu sitede sipariş durumu değiştirilemez.</param>
public sealed record WmsReturnClaimOrderStatusSettingResponse(
    Guid ExtensionId,
    string ExtensionName,
    bool IsEnabled,
    string? RequestedStatusCode,
    string? PartialRequestedStatusCode,
    string? ApprovedStatusCode,
    string? RejectedStatusCode,
    IReadOnlyList<WmsReturnClaimOrderStatusOption> Statuses);

/// <summary>Sitede seçilebilen sipariş durumu.</summary>
/// <param name="IsReturnStatus">İade durumu; talep açılınca yalnız bunlar seçilebilir.</param>
public sealed record WmsReturnClaimOrderStatusOption(string Code, string Name, bool IsReturnStatus);

/// <summary>Kaydedilecek sipariş durumu ayarı; açıksa en az bir adım için durum seçilmiş olmalıdır.</summary>
public sealed record SaveWmsReturnClaimOrderStatusSettingRequest(
    Guid ExtensionId,
    bool IsEnabled,
    string? RequestedStatusCode,
    string? PartialRequestedStatusCode,
    string? ApprovedStatusCode,
    string? RejectedStatusCode);
