using System;

namespace CartReminder.Application.DTOs;

/// <summary>
/// Hatırlatmaların filtreli sayfası. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur. <see cref="SearchTerm"/> sipariş
/// numarası, müşteri adı ve çek kodunda aranır; tarihler kaydın açıldığı gündür (dahil).
/// </summary>
/// <param name="StatusCode">1 Bekliyor, 2 Gönderiliyor, 3 Gönderildi, 4 Gönderilemedi, 5 Gönderilmedi.</param>
public sealed record CartReminderMessagePagedRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    byte? StatusCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Hatırlatma kaydı. Telefon maskeli döner.</summary>
/// <param name="OrderNumber">Mağaza panelinde görünen numara; numarası olmayan sitede (ikas) null.</param>
/// <param name="ReasonMessage">SMS neden gitmedi; giden SMS'te null.</param>
/// <param name="SendAfterDate">Bekleyen SMS'in gönderileceği an (UTC); beklemeyen kayıtta null.</param>
/// <param name="VoucherError">Çek açılamadıysa nedeni; SMS çeksiz metinle gitmiştir.</param>
/// <param name="CanSend">Kayıt panelden şimdi gönderilebilir mi (bir siparişe ikinci SMS gitmez).</param>
public sealed record CartReminderMessageResponse(
    Guid Id,
    string? OrderNumber,
    DateTime OrderDate,
    decimal? OrderAmount,
    string? CurrencyCode,
    string? CustomerName,
    string? MaskedPhone,
    string? Message,
    string? SmsProviderCode,
    byte StatusCode,
    string? ReasonMessage,
    bool IsManual,
    DateTime? SendAfterDate,
    DateTime? SentDate,
    int TryCount,
    string? VoucherCode,
    string? VoucherDiscountType,
    decimal? VoucherDiscountValue,
    DateOnly? VoucherEndDate,
    string? VoucherError,
    DateTime CreatedDate,
    bool CanSend);

/// <summary>Listedeki kaydı şimdi gönderir; bekleme süresine ve gönderim saatine bakılmaz.</summary>
public sealed record SendCartReminderMessageRequest(Guid Id);

/// <summary>
/// Sipariş numarasıyla ya da listedeki ödemesiz siparişin <see cref="CartReminderUnpaidOrderResponse.Reference"/>'ıyla hatırlatma
/// gönderir (ödemesi yine siteden kontrol edilir).
/// </summary>
public sealed record SendCartReminderOrderRequest(string OrderNumber);

/// <summary>Seçili SMS terminaliyle örnek değerlerle deneme SMS'i; sitede hediye çeki açılmaz.</summary>
/// <param name="IsVoucher">Hediye çekli metin gönderilsin mi.</param>
public sealed record SendCartReminderTestRequest(string PhoneNumber, bool IsVoucher);

/// <summary>Deneme SMS'inin sonucu.</summary>
public sealed record CartReminderTestResponse(
    bool IsSuccess,
    string Message,
    string? ErrorMessage);

/// <summary>Sitede şu an ödemesi bulunmayan sipariş (SMS göndermeden kuralı görmek için).</summary>
/// <param name="Reference">Kaydın sitedeki anahtarı; ekranda gösterilmez, gönderirken geri yollanır.</param>
/// <param name="OrderNumber">Mağaza panelinde görünen numara; numarası olmayan sitede (ikas) null.</param>
/// <param name="ReminderStatusCode">Siparişin hatırlatma kaydı varsa durumu; yoksa null.</param>
public sealed record CartReminderUnpaidOrderResponse(
    string Reference,
    string? OrderNumber,
    DateTime OrderDate,
    string? StatusName,
    string? CustomerName,
    string? MaskedPhone,
    decimal? OrderAmount,
    string? CurrencyCode,
    byte? ReminderStatusCode);
