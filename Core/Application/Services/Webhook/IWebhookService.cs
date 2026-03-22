using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Webhook işlemlerini yöneten servis interface'i.
/// Customer, Conversation, Message, CustomerDescription, CustomerContact, CustomerAddress oluşturur.
/// </summary>
public interface IWebhookService
{
    /// <summary>
    /// Gelen mesajları işler: Customer yoksa oluşturur, Conversation yoksa oluşturur, Message'ları kaydeder.
    /// </summary>
    Task<IncomingMessageResult> ProcessIncomingMessageAsync(IncomingMessageRequest request);
}

/// <summary>
/// Gelen mesaj isteği.
/// </summary>
public record IncomingMessageRequest(
    // Platform bilgileri
    Guid? UserIntegrationUserSocialMediaAccountId,

    // Sosyal medya hesap bilgisi (Customer için)
    Guid SocialMediaAccountId,

    // Firma bilgisi
    Guid CompanyId,

    // Müşteri bilgileri (Customer)
    string CustomerPlatformAccountId,
    string CustomerPlatformUsername,
    string CustomerPlatformName,

    // Müşteri detayları (CustomerDescription) - Opsiyonel
    string? FirstName,
    string? LastName,
    string? Description,
    string LangCode,

    // Mesajlar - Liste şeklinde gelebilir
    List<IncomingMessageItem>? Messages,

    // Müşteri iletişim bilgileri - Liste şeklinde gelebilir
    List<IncomingContactItem>? Contacts,

    // Müşteri adresi - Text olarak gelir, DB'de eşleştirilir
    IncomingAddressItem? Address,

    // Oluşturan kullanıcı (işletme sahibi)
    Guid UserId
);

/// <summary>
/// Gelen mesaj bilgisi.
/// </summary>
public record IncomingMessageItem(
    string PlatformMessageId,
    string? MessageText,
    string? FileUrl,
    string? FileType,
    string? StoryUrl
);

/// <summary>
/// Gelen iletişim bilgisi.
/// </summary>
public record IncomingContactItem(
    Guid ContactTypeId,
    string Value,
    bool IsDefault = false
);

/// <summary>
/// Gelen adres bilgisi (Text olarak).
/// </summary>
public record IncomingAddressItem(
    string? AddressLine,
    string? CityName,
    string? DistrictName,
    string? CountryName,
    string? PostalCode,
    bool IsDefault = true
);

/// <summary>
/// Gelen mesaj işleme sonucu.
/// </summary>
public record IncomingMessageResult(
    bool IsNewCustomer,
    bool IsNewConversation,
    Guid CustomerId,
    Guid ConversationId,
    List<Guid> MessageIds,
    DateTime CreatedDate
);
