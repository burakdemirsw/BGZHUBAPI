using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify müşteri sorgu parametreleri. CustomerId verilirse tekil sorgu yapılır; aksi halde filtreler
/// Shopify arama söz dizimine (email:, phone:, first_name:, last_name:) çevrilip cursor sayfalama ile listelenir.
/// </summary>
/// <param name="CustomerId">Sayısal ID (örn. 123) veya GID (gid://shopify/Customer/123).</param>
/// <param name="Search">Ad, e-posta, telefon üzerinde serbest metin arama.</param>
/// <param name="Limit">Sayfa boyutu (en fazla 50).</param>
/// <param name="After">Bir önceki sayfanın endCursor değeri.</param>
public sealed record ShopifyCustomerQuery(
    string? CustomerId = null,
    string? Email = null,
    string? Phone = null,
    string? FirstName = null,
    string? LastName = null,
    string? Search = null,
    int Limit = 10,
    string? After = null);

/// <summary>
/// Shopify müşteri listeleme sonucu (cursor sayfalama).
/// </summary>
public sealed record ShopifyCustomerPage(
    List<ShopifyCustomerDetail> Customers,
    bool HasNextPage,
    string? EndCursor);

/// <summary>
/// Shopify müşteri kaydı. email/phone alanları Admin API'de kullanımdan kaldırıldığı için
/// defaultEmailAddress / defaultPhoneNumber nesneleri kullanılır.
/// </summary>
public sealed class ShopifyCustomerDetail
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("defaultEmailAddress")]
    public ShopifyCustomerEmailAddress? DefaultEmailAddress { get; set; }

    [JsonPropertyName("defaultPhoneNumber")]
    public ShopifyCustomerPhoneNumber? DefaultPhoneNumber { get; set; }

    /// <summary>UnsignedInt64 Shopify tarafında string olarak serileştirilir.</summary>
    [JsonPropertyName("numberOfOrders")]
    public string? NumberOfOrders { get; set; }

    [JsonPropertyName("amountSpent")]
    public ShopifyMoney? AmountSpent { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public string? UpdatedAt { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("verifiedEmail")]
    public bool? VerifiedEmail { get; set; }

    [JsonPropertyName("locale")]
    public string? Locale { get; set; }

    [JsonPropertyName("defaultAddress")]
    public ShopifyAddress? DefaultAddress { get; set; }

    [JsonPropertyName("lastOrder")]
    public ShopifyCustomerLastOrder? LastOrder { get; set; }
}

public sealed class ShopifyCustomerPhoneNumber
{
    [JsonPropertyName("phoneNumber")]
    public string? PhoneNumber { get; set; }

    [JsonPropertyName("marketingState")]
    public string? MarketingState { get; set; }
}

public sealed class ShopifyCustomerLastOrder
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }
}
