using System;

namespace Storefront.Application.DTOs.Conversation;

/// <summary>
/// Sohbete yazamayan numara. Phone okunur biçimdedir ("0532 123 45 67"). VisitorName ve SessionId numaranın son
/// sohbetindendir; hiç sohbet açmadıysa boştur.
/// </summary>
public record StorefrontBlockedPhoneResponse(
    Guid Id,
    string Phone,
    string? Note,
    string? VisitorName,
    Guid? SessionId,
    string? BlockedByName,
    DateTime CreatedDate);

/// <summary>Numarayı engeller. Note: neden engellendiği (isteğe bağlı); ziyaretçiye gösterilmez.</summary>
public record AddStorefrontBlockedPhoneRequest(string? Phone, string? Note = null);

/// <summary>Numaranın engelini kaldırır.</summary>
public record RemoveStorefrontBlockedPhoneRequest(Guid Id);
