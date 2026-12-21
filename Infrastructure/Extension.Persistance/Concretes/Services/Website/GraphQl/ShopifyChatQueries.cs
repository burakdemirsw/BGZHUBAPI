using System.Collections.Generic;
using System.Linq;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>
/// AI Sohbet'in Shopify araçlarının sorguları (<see cref="ShopifyChatService"/>, <see cref="ShopifyAdminApiService"/>). Tek sorgunun
/// maliyeti 1000 puanı aşamaz: sayfa boyları alanlara göre seçildi, alan eklenirken yeniden hesaplanır.
/// </summary>
internal static class ShopifyChatQueries
{
    // Sipariş başına ~210 puan (30 satır × 6 + diğerleri); numarayla aramada en çok 3 sipariş istenir.
    private const string OrderDetailFields = """
        id
        name
        createdAt
        cancelledAt
        cancelReason
        displayFinancialStatus
        displayFulfillmentStatus
        paymentGatewayNames
        sourceName
        email
        phone
        note
        tags
        discountCodes
        currencyCode
        totalPriceSet { shopMoney { amount currencyCode } }
        currentTotalPriceSet { shopMoney { amount } }
        subtotalPriceSet { shopMoney { amount } }
        totalShippingPriceSet { shopMoney { amount } }
        totalTaxSet { shopMoney { amount } }
        totalDiscountsSet { shopMoney { amount } }
        totalRefundedSet { shopMoney { amount } }
        shippingLine { title }
        customer { displayName defaultEmailAddress { emailAddress } defaultPhoneNumber { phoneNumber } }
        shippingAddress { name company address1 address2 city province zip countryCodeV2 phone }
        billingAddress { name company address1 address2 city province zip countryCodeV2 phone }
        lineItems(first: 30) {
          nodes {
            name
            variantTitle
            sku
            quantity
            currentQuantity
            variant { barcode }
            originalUnitPriceSet { shopMoney { amount } }
            discountedUnitPriceSet { shopMoney { amount } }
          }
        }
        fulfillments(first: 10) {
          id
          status
          displayStatus
          createdAt
          trackingInfo(first: 3) { company number url }
        }
        """;

    public const string OrderById = $$"""
        query ChatOrderById($id: ID!) {
          order(id: $id) {
            {{OrderDetailFields}}
          }
        }
        """;

    public const string OrdersBySearch = $$"""
        query ChatOrdersBySearch($query: String!) {
          orders(first: 3, query: $query) {
            nodes {
              {{OrderDetailFields}}
            }
          }
        }
        """;

    // Liste sorgusu: sipariş başına ~45 puan (10 satır × 3 + diğerleri), sayfa en çok 10 sipariş. Adres, fatura ve indirim ayrıntısı
    // yalnız detayda (OrderDetailFields) okunur.
    private const string OrderListFields = """
        id
        name
        createdAt
        cancelledAt
        displayFinancialStatus
        displayFulfillmentStatus
        paymentGatewayNames
        sourceName
        email
        tags
        currencyCode
        totalPriceSet { shopMoney { amount currencyCode } }
        currentTotalPriceSet { shopMoney { amount } }
        totalShippingPriceSet { shopMoney { amount } }
        shippingLine { title }
        customer { displayName }
        shippingAddress { name city province countryCodeV2 }
        lineItems(first: 10) {
          nodes {
            name
            variantTitle
            sku
            quantity
            currentQuantity
            discountedUnitPriceSet { shopMoney { amount } }
          }
        }
        fulfillments(first: 3) {
          id
          status
          displayStatus
          createdAt
          trackingInfo(first: 1) { company number url }
        }
        """;

    /// <summary>En yeni önce sipariş listesi. Değişkenler: first (en çok 10), after, query.</summary>
    public const string OrderList = $$"""
        query ChatOrderList($first: Int!, $after: String, $query: String) {
          orders(first: $first, after: $after, query: $query, sortKey: CREATED_AT, reverse: true) {
            pageInfo { hasNextPage endCursor }
            nodes {
              {{OrderListFields}}
            }
          }
        }
        """;

    public const string OrdersCount = """
        query ChatOrdersCount($query: String) {
          ordersCount(query: $query) { count precision }
        }
        """;

    public const string Locations = """
        query ChatLocations {
          locations(first: 50) {
            nodes { id name isActive fulfillsOnlineOrders address { city } }
          }
        }
        """;

    /// <summary>Satış özeti sayfası: sipariş başına ~22 puan, sayfa <see cref="SalesPageSize"/> sipariş.</summary>
    public const int SalesPageSize = 40;

    /// <summary>Özetin ürün sayımı sipariş başına bu kadar satırdan yapılır.</summary>
    public const int SalesMaxLinesPerOrder = 10;

    public const string SalesOrders = """
        query ChatSalesOrders($first: Int!, $after: String, $query: String) {
          orders(first: $first, after: $after, query: $query, sortKey: CREATED_AT) {
            pageInfo { hasNextPage endCursor }
            nodes {
              id
              name
              createdAt
              cancelledAt
              test
              displayFinancialStatus
              displayFulfillmentStatus
              sourceName
              paymentGatewayNames
              discountCodes
              tags
              totalPriceSet { shopMoney { amount currencyCode } }
              currentTotalPriceSet { shopMoney { amount } }
              totalShippingPriceSet { shopMoney { amount } }
              totalTaxSet { shopMoney { amount } }
              shippingLine { title }
              lineItems(first: 10) { nodes { name sku currentQuantity } }
            }
          }
        }
        """;

    /// <summary>Barkod ya da SKU'ya uyan varyantlar, depo stoklarıyla (~70 puan / varyant).</summary>
    public const string VariantsByCode = """
        query ChatVariantsByCode($query: String!) {
          shop { currencyCode }
          productVariants(first: 5, query: $query) {
            nodes {
              id
              title
              sku
              barcode
              price
              compareAtPrice
              product { id title }
              inventoryItem {
                id
                tracked
                inventoryLevels(first: 20) {
                  nodes {
                    location { id name }
                    quantities(names: ["available"]) { name quantity }
                  }
                }
              }
            }
          }
        }
        """;

    /// <summary>2026-04 ve sonrası: her satırda changeFromQuantity, @idempotent anahtarı (2026-07'den itibaren zorunlu).</summary>
    public const string SetStocks = """
        mutation ChatSetStocks($input: InventorySetQuantitiesInput!, $key: String!) {
          inventorySetQuantities(input: $input) @idempotent(key: $key) {
            inventoryAdjustmentGroup { id }
            userErrors { field message code }
          }
        }
        """;

    /// <summary>2026-04 öncesi: ignoreCompareQuantity ile, anahtarsız.</summary>
    public const string SetStocksLegacy = """
        mutation ChatSetStocksLegacy($input: InventorySetQuantitiesInput!) {
          inventorySetQuantities(input: $input) {
            inventoryAdjustmentGroup { id }
            userErrors { field message code }
          }
        }
        """;

    public const string UpdateVariantPrices = """
        mutation ChatUpdatePrices($productId: ID!, $variants: [ProductVariantsBulkInput!]!) {
          productVariantsBulkUpdate(productId: $productId, variants: $variants) {
            productVariants { id price compareAtPrice }
            userErrors { field message }
          }
        }
        """;

    public const string FulfillmentOrders = """
        query ChatFulfillmentOrders($id: ID!) {
          order(id: $id) {
            fulfillmentOrders(first: 20) {
              nodes { id status supportedActions { action } }
            }
          }
        }
        """;

    /// <summary>Kargoya verme. Eski sürümlerde mutation <c>fulfillmentCreateV2</c>, girdi tipi <c>FulfillmentV2Input</c>'tur.</summary>
    public static string CreateFulfillment(bool legacy) => $$"""
        mutation ChatCreateFulfillment($fulfillment: {{(legacy ? "FulfillmentV2Input" : "FulfillmentInput")}}!) {
          {{(legacy ? "fulfillmentCreateV2" : "fulfillmentCreate")}}(fulfillment: $fulfillment) {
            fulfillment { id status }
            userErrors { field message }
          }
        }
        """;

    /// <summary>Takip bilgisi. Eski sürümlerde mutation <c>fulfillmentTrackingInfoUpdateV2</c>'dir.</summary>
    public static string UpdateTracking(bool legacy) => $$"""
        mutation ChatUpdateTracking($fulfillmentId: ID!, $trackingInfoInput: FulfillmentTrackingInput!, $notifyCustomer: Boolean) {
          {{(legacy ? "fulfillmentTrackingInfoUpdateV2" : "fulfillmentTrackingInfoUpdate")}}(fulfillmentId: $fulfillmentId, trackingInfoInput: $trackingInfoInput, notifyCustomer: $notifyCustomer) {
            fulfillment { id }
            userErrors { field message }
          }
        }
        """;

    public const string CreateFulfillmentEvent = """
        mutation ChatFulfillmentEvent($fulfillmentEvent: FulfillmentEventInput!) {
          fulfillmentEventCreate(fulfillmentEvent: $fulfillmentEvent) {
            fulfillmentEvent { id status }
            userErrors { field message }
          }
        }
        """;

    // ── Introspection (ShopifyAdminApiService) ──

    private const string TypeRef = "kind name ofType { kind name ofType { kind name ofType { kind name ofType { kind name } } } }";

    /// <summary>Kök tipin (QueryRoot / Mutation) alanları argümanlarıyla. Yanıt büyüktür, önbelleğe alınır.</summary>
    public static string RootFields(string rootProperty) => $$"""
        query ChatRootFields {
          __schema {
            {{rootProperty}} {
              fields {
                name
                description
                args { name description defaultValue type { {{TypeRef}} } }
                type { {{TypeRef}} }
              }
            }
          }
        }
        """;

    /// <summary>Adı verilen tiplerin tanımı, tek istekte (takma adlar t0, t1…).</summary>
    public static string Types(IReadOnlyList<string> typeNames) => $$"""
        query ChatTypes {
          {{string.Join("\n  ", typeNames.Select((name, index) => $"t{index}: __type(name: \"{name}\") {{ ...TypeDefinition }}"))}}
        }
        fragment TypeDefinition on __Type {
          kind
          name
          description
          fields { name description args { name type { {{TypeRef}} } } type { {{TypeRef}} } }
          inputFields { name description defaultValue type { {{TypeRef}} } }
          enumValues { name }
          possibleTypes { name }
        }
        """;
}
