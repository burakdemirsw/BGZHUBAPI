using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// Gönderim kayıtlarının filtreli sayfası. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// <see cref="SearchTerm"/> sipariş numarası ve müşteri adında aranır; tarihler kaydın açıldığı gündür (dahil).
/// </summary>
/// <param name="OrderStatusCode">Sitenin sipariş durumu kodu (ör. Ticimax 6 Kargoya Verildi).</param>
/// <param name="StatusCode">1 Gönderiliyor, 2 Gönderildi, 3 Başarısız, 4 Takip numarası bekleniyor, 5 Sessiz saatin bitmesi bekleniyor.</param>
public sealed record OrderSmsMessagePagedRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? OrderStatusCode = null,
    byte? StatusCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Gönderim kaydı. Telefon maskeli döner.</summary>
/// <param name="OrderStatusName">SMS'i tetikleyen sipariş durumunun adı.</param>
/// <param name="CanRetry">Kayıt panelden gönderilebilir mi (başarısız ya da sessiz saatte bekleyen; gönderilmiş SMS tekrar gönderilmez).</param>
/// <param name="SendAfterDate">Sessiz saatte bekleyen SMS'in gönderileceği an (UTC); beklemeyen kayıtta null.</param>
public sealed record OrderSmsMessageResponse(
    Guid Id,
    string OrderNumber,
    string OrderStatusCode,
    string OrderStatusName,
    string? CustomerName,
    string? MaskedPhone,
    string? Message,
    string? SmsProviderCode,
    byte StatusCode,
    int TryCount,
    DateTime? LastTryDate,
    DateTime? SentDate,
    string? ErrorMessage,
    DateTime CreatedDate,
    bool CanRetry,
    DateTime? SendAfterDate = null);

/// <summary>Kaydı şimdi gönderir; sessiz saate bakılmaz.</summary>
public sealed record RetryOrderSmsMessageRequest(Guid Id);
