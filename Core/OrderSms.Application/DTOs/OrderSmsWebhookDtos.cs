namespace OrderSms.Application.DTOs;

/// <summary>
/// Ticimax "Sipariş Durumu Değiştirildi" bildirimi (webhook). Ticimax gövdede <c>user</c>, <c>pass</c> ve <c>data</c>
/// (Siparis: ID, SiparisDurumu, SiparisNo, Tutar, UyeID, UyeMail, UyeCep) gönderir; Api katmanı JSON ya da form gövdesini
/// buna çevirir.
/// </summary>
/// <param name="UserName">Ticimax'te webhook'a girilen kullanıcı adı (<c>user</c>); şirketi bulur.</param>
/// <param name="Password">Ticimax'te webhook'a girilen şifre (<c>pass</c>).</param>
/// <param name="OrderId">data.ID</param>
/// <param name="OrderNumber">data.SiparisNo</param>
/// <param name="StatusCode">data.SiparisDurumu (WebSiparis.Durum ile aynı kodlar).</param>
/// <param name="Payload">data'nın kendisi (şifresiz), kayıt için.</param>
public sealed record TicimaxOrderWebhookRequest(
    string? UserName,
    string? Password,
    string? OrderId,
    string? OrderNumber,
    string? StatusCode,
    string? Payload);

/// <summary>Bildirim alındı. <see cref="IsAccepted"/> false ise kaydedildi ama SMS için işlenmeyecek (ör. uygulama kapalı).</summary>
public sealed record OrderSmsWebhookAckResponse(
    bool IsAccepted,
    string Message);
