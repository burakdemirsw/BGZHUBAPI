using System;

namespace Storefront.Application.DTOs.Order;

/// <summary>
/// Sohbet başında girilen telefonun sitedeki üyelerde aranması isteği. Phone: 5XXXXXXXXX (arama sırada beklerken numara
/// değiştiyse yapılmaz). ClientIp: bulunan üye müşteri olarak kaydedilirken yazılır.
/// </summary>
public sealed record StorefrontMemberLookup(Guid SessionId, string Phone, string? ClientIp);
