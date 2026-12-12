using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.DTOs.Customer;

/// <summary>
/// Panel: sohbetten kaydolan müşterilerin listesi. Şirket istekte gelmez, oturumdaki kullanıcıdan çözülür. Search: ad,
/// telefon, e-posta ve sipariş no. HasOrder: true yalnız siparişi olanlar, false yalnız siparişi olmayanlar, boş hepsi.
/// </summary>
public record StorefrontCustomerListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? HasOrder = null);

/// <summary>
/// Listedeki müşteri. OrderCount / OrderTotal yalnız e-ticaret sitesine iletilen siparişleri sayar; OrderTotal,
/// siparişlerin para birimi tek değilse boştur.
/// </summary>
public record StorefrontCustomerListItemResponse(
    Guid Id,
    string FullName,
    string? Phone,
    string? Email,
    string? CityName,
    string? DistrictName,
    int OrderCount,
    decimal? OrderTotal,
    string? CurrencyCode,
    DateTime? LastOrderDate,
    DateTime CreatedDate);

/// <summary>Aramadan bağımsız özet: bütün müşteriler, siparişi olanlar, son 30 günde kaydolanlar.</summary>
public record StorefrontCustomerCountsResponse(int All, int WithOrder, int NewLast30Days);

public record StorefrontCustomerListResponse(
    IReadOnlyList<StorefrontCustomerListItemResponse> Items,
    int TotalCount,
    StorefrontCustomerCountsResponse Counts);

public record StorefrontCustomerIdRequest(Guid Id);

/// <summary>Müşterinin kayıtlı adresi. Type: shipping (teslimat) / billing (fatura).</summary>
public record StorefrontCustomerAddressResponse(
    string Type,
    string? Title,
    string RecipientName,
    string? RecipientPhone,
    string CityName,
    string DistrictName,
    string? QuarterName,
    string Address,
    string? ZipCode,
    bool IsDefault);

/// <summary>Müşterinin siparişi; SessionId siparişin verildiği sohbettir (Sohbetler ekranına bağlantı için).</summary>
public record StorefrontCustomerOrderResponse(Guid SessionId, StorefrontConversationOrderResponse Order);

/// <summary>Müşterinin sohbeti (Sohbetler ekranına bağlantı için).</summary>
public record StorefrontCustomerConversationResponse(
    Guid SessionId,
    string? LastMessagePreview,
    DateTime? LastMessageDate,
    int MessageCount);

/// <summary>
/// Müşteri kartı. T.C. kimlik numarası bilerek dönmez (yalnız siparişle birlikte e-ticaret sitesine iletilir).
/// </summary>
public record StorefrontCustomerDetailResponse(
    Guid Id,
    string FullName,
    bool IsIndividual,
    string? CompanyName,
    string? TaxOffice,
    string? TaxNumber,
    string? Phone,
    bool IsPhoneConfirmed,
    string? Email,
    bool IsSendAdvertSms,
    bool IsSendAdvertMail,
    DateTime CreatedDate,
    IReadOnlyList<StorefrontCustomerAddressResponse> Addresses,
    IReadOnlyList<StorefrontCustomerOrderResponse> Orders,
    IReadOnlyList<StorefrontCustomerConversationResponse> Conversations);
