using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify Admin GraphQL orders query response modeli.
/// </summary>
public sealed class ShopifyOrdersGraphqlResponse
{
    [JsonPropertyName("data")]
    public ShopifyOrdersData? Data { get; set; }

    [JsonPropertyName("errors")]
    public List<ShopifyGraphqlError>? Errors { get; set; }
}

public sealed class ShopifyGraphqlError
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public sealed class ShopifyOrdersData
{
    [JsonPropertyName("order")]
    public ShopifyOrder? Order { get; set; }

    [JsonPropertyName("orders")]
    public ShopifyOrderConnection? Orders { get; set; }
}

public sealed class ShopifyOrderConnection
{
    [JsonPropertyName("edges")]
    public List<ShopifyOrderEdge>? Edges { get; set; }

    [JsonPropertyName("pageInfo")]
    public ShopifyPageInfo? PageInfo { get; set; }
}

public sealed class ShopifyPageInfo
{
    [JsonPropertyName("hasNextPage")]
    public bool HasNextPage { get; set; }

    [JsonPropertyName("endCursor")]
    public string? EndCursor { get; set; }
}

public sealed class ShopifyOrderEdge
{
    [JsonPropertyName("cursor")]
    public string? Cursor { get; set; }

    [JsonPropertyName("node")]
    public ShopifyOrder? Node { get; set; }
}

public sealed class ShopifyOrder
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("number")]
    public int? Number { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("processedAt")]
    public string? ProcessedAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public string? UpdatedAt { get; set; }

    [JsonPropertyName("cancelledAt")]
    public string? CancelledAt { get; set; }

    [JsonPropertyName("closedAt")]
    public string? ClosedAt { get; set; }

    [JsonPropertyName("displayFinancialStatus")]
    public string? DisplayFinancialStatus { get; set; }

    [JsonPropertyName("displayFulfillmentStatus")]
    public string? DisplayFulfillmentStatus { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("totalPriceSet")]
    public ShopifyMoneyBag? TotalPriceSet { get; set; }

    [JsonPropertyName("subtotalPriceSet")]
    public ShopifyMoneyBag? SubtotalPriceSet { get; set; }

    [JsonPropertyName("totalTaxSet")]
    public ShopifyMoneyBag? TotalTaxSet { get; set; }

    [JsonPropertyName("totalDiscountsSet")]
    public ShopifyMoneyBag? TotalDiscountsSet { get; set; }

    [JsonPropertyName("totalShippingPriceSet")]
    public ShopifyMoneyBag? TotalShippingPriceSet { get; set; }

    [JsonPropertyName("customer")]
    public ShopifyCustomer? Customer { get; set; }

    [JsonPropertyName("shippingAddress")]
    public ShopifyAddress? ShippingAddress { get; set; }

    [JsonPropertyName("billingAddress")]
    public ShopifyAddress? BillingAddress { get; set; }

    [JsonPropertyName("lineItems")]
    public ShopifyLineItemConnection? LineItems { get; set; }

    [JsonPropertyName("fulfillments")]
    public List<ShopifyFulfillment>? Fulfillments { get; set; }
}

public sealed class ShopifyMoneyBag
{
    [JsonPropertyName("shopMoney")]
    public ShopifyMoney? ShopMoney { get; set; }
}

public sealed class ShopifyMoney
{
    [JsonPropertyName("amount")]
    public string? Amount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }
}

public sealed class ShopifyCustomer
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("defaultEmailAddress")]
    public ShopifyCustomerEmailAddress? DefaultEmailAddress { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }
}

public sealed class ShopifyCustomerEmailAddress
{
    [JsonPropertyName("emailAddress")]
    public string? EmailAddress { get; set; }

    [JsonPropertyName("marketingState")]
    public string? MarketingState { get; set; }
}

public sealed class ShopifyAddress
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("address1")]
    public string? Address1 { get; set; }

    [JsonPropertyName("address2")]
    public string? Address2 { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("province")]
    public string? Province { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("countryCodeV2")]
    public string? CountryCodeV2 { get; set; }

    [JsonPropertyName("zip")]
    public string? Zip { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }
}

public sealed class ShopifyLineItemConnection
{
    [JsonPropertyName("edges")]
    public List<ShopifyLineItemEdge>? Edges { get; set; }
}

public sealed class ShopifyLineItemEdge
{
    [JsonPropertyName("node")]
    public ShopifyLineItem? Node { get; set; }
}

public sealed class ShopifyLineItem
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("variantTitle")]
    public string? VariantTitle { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("originalUnitPriceSet")]
    public ShopifyMoneyBag? OriginalUnitPriceSet { get; set; }

    [JsonPropertyName("discountedUnitPriceSet")]
    public ShopifyMoneyBag? DiscountedUnitPriceSet { get; set; }

    [JsonPropertyName("variant")]
    public ShopifyVariant? Variant { get; set; }
}

public sealed class ShopifyVariant
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }
}

public sealed class ShopifyFulfillment
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("trackingInfo")]
    public List<ShopifyTrackingInfo>? TrackingInfo { get; set; }
}

public sealed class ShopifyTrackingInfo
{
    [JsonPropertyName("number")]
    public string? Number { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("company")]
    public string? Company { get; set; }
}
