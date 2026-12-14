namespace Extension.Application.DTOs.OrderTracking;

/// <summary>E-ticaret sitesinde iade akışında seçilebilen sipariş durumu.</summary>
/// <param name="Code">Sitenin durum kodu, metin olarak (Ticimax: WebSiparisDurumlari sayısı).</param>
/// <param name="IsReturnStatus">
/// İade akışının durumu. Talep açılınca yalnız bunlar seçilebilir: talep iptal edilince siparişin geri alınacağı bundan
/// anlaşılır.
/// </param>
public sealed record OrderReturnStatusOption(string Code, string Name, bool IsReturnStatus);

/// <summary>
/// Şirketin bir e-ticaret sitesi için seçtiği kural: iade talebinin hangi adımında sipariş hangi duruma geçer. Boş kod o
/// adımda sipariş durumunun değişmediği anlamına gelir.
/// </summary>
/// <param name="RequestedStatusCode">Siparişin iade edilebilir bütün ürünleri için talep açılınca.</param>
/// <param name="PartialRequestedStatusCode">Siparişin bir kısmı için talep açılınca.</param>
/// <param name="ApprovedStatusCode">Talep onaylanınca.</param>
/// <param name="RejectedStatusCode">Talep reddedilince.</param>
public sealed record OrderReturnStatusRule(
    bool IsEnabled,
    string? RequestedStatusCode,
    string? PartialRequestedStatusCode,
    string? ApprovedStatusCode,
    string? RejectedStatusCode);
