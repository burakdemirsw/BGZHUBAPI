using System;
using System.Collections.Generic;

namespace Application.DTOs.SubscriptionPayment;

/// <summary>Ödemede alınan ürün (lisans ya da AI kredisi); NetAmount KDV hariç TL tutarı, elle yazılan ödemede boş.</summary>
public record SubscriptionPaymentLineResponse(string? ProductCode, string? ProductName, decimal? NetAmount);

/// <param name="Lines">Alınan ürünler; satır kaydı olmayan ödemede boş liste.</param>
/// <param name="AwaitsApproval">Müşterinin bildirdiği havale; Sistem Yöneticisi onaylayınca ya da reddedince sonuçlanır.</param>
/// <param name="VoucherCode">Sepette kullanılan hediye çeki; DiscountAmount düşülen indirimdir (KDV hariç TL).</param>
public record SubscriptionPaymentResponse(
    Guid Id,
    Guid CompanyId,
    string? CompanyName,
    Guid? SubscriptionId,
    decimal Amount,
    string Currency,
    string? PaymentMethod,
    DateTime PaymentDate,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string Status,
    string? Description,
    decimal? NetAmount,
    decimal? VatRate,
    List<SubscriptionPaymentLineResponse> Lines,
    bool AwaitsApproval = false,
    string? VoucherCode = null,
    decimal? DiscountAmount = null);

public record CreateSubscriptionPaymentRequest(
    Guid CompanyId,
    Guid SubscriptionId,
    decimal Amount,
    string Currency,
    string? PaymentMethod,
    DateTime PaymentDate,
    bool IsSuccess,
    string? ErrorMessage);
