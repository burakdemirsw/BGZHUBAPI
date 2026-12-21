using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;
/// <summary>
/// Shopify Admin GraphQL sorgu tanımları. Servis sadece HTTP/akış yönetir; sorgu metni burada yaşar.
/// </summary>
internal static class ShopifyGraphQlQueries
{
    /// <summary>
    /// Ürünleri güncellenme tarihine göre cursor sayfalama ile listeler. Değişkenler: first, after, query.
    /// </summary>
    public const string Products = """
        query GetProducts($first: Int!, $after: String, $query: String) {
          products(first: $first, after: $after, query: $query, sortKey: UPDATED_AT, reverse: true) {
            nodes {
              id
              title
              handle
              status
              vendor
              productType
              tags
              totalInventory
              onlineStoreUrl
              priceRangeV2 {
                minVariantPrice { amount currencyCode }
                maxVariantPrice { amount currencyCode }
              }
              variants(first: 10) {
                nodes {
                  id
                  title
                  sku
                  barcode
                  price
                  inventoryQuantity
                }
              }
            }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    // Detaylı ürün sorgularının varyant alanları; ilk sayfa ürünle birlikte, kalanı ProductVariantsPage ile gelir.
    private const string ProductDetailVariantFields = """
                  id
                  title
                  sku
                  barcode
                  price
                  compareAtPrice
                  inventoryQuantity
                  selectedOptions { name value }
        """;

    /// <summary>
    /// Ürünleri WMS aktarımı için gereken tüm alanlarla (açıklama, görsel, varyant seçenekleri) listeler.
    /// Değişkenler: first, after, query, sortKey. Varyantların ilk 50'si gelir; fazlası
    /// <see cref="ProductVariantsPage"/> ile tamamlanır. Maliyet ≈ first × 105 puan olduğundan first en fazla 5'tir.
    /// </summary>
    public const string ProductDetails = $$"""
        query GetProductDetails($first: Int!, $after: String, $query: String, $sortKey: ProductSortKeys) {
          products(first: $first, after: $after, query: $query, sortKey: $sortKey, reverse: true) {
            nodes {
              id
              title
              handle
              status
              vendor
              productType
              tags
              description
              createdAt
              updatedAt
              totalInventory
              onlineStoreUrl
              featuredMedia { preview { image { url } } }
              variants(first: 50) {
                nodes {
        {{ProductDetailVariantFields}}
                }
                pageInfo { hasNextPage endCursor }
              }
            }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    /// <summary>
    /// Tek ürünün varyantlarını cursor ile sayfalar (50'den fazla varyantlı ürünler için). Değişkenler: id, after.
    /// </summary>
    public const string ProductVariantsPage = $$"""
        query GetProductVariants($id: ID!, $after: String) {
          product(id: $id) {
            variants(first: 100, after: $after) {
              nodes {
        {{ProductDetailVariantFields}}
              }
              pageInfo { hasNextPage endCursor }
            }
          }
        }
        """;

    /// <summary>
    /// Varyantların lokasyon bazlı stok bilgisini getirir. Değişkenler: first, query.
    /// </summary>
    public const string Stock = """
        query GetStock($first: Int!, $query: String!) {
          productVariants(first: $first, query: $query) {
            nodes {
              id
              title
              displayName
              sku
              barcode
              price
              inventoryQuantity
              product { id title handle }
              inventoryItem {
                id
                tracked
                inventoryLevels(first: 10) {
                  nodes {
                    location { id name }
                    quantities(names: ["available", "on_hand", "committed", "incoming"]) {
                      name
                      quantity
                    }
                  }
                }
              }
            }
          }
        }
        """;

    // Liste sorgusunda sayfa başına maliyet 1000 puan sınırının altında kalsın diye alan seti tekil sorguya göre dardır.
    private const string OrderListFields = """
        id
        name
        createdAt
        processedAt
        cancelledAt
        updatedAt
        displayFulfillmentStatus
        displayFinancialStatus
        currencyCode
        email
        phone
        note
        tags
        subtotalPriceSet { shopMoney { amount currencyCode } }
        totalPriceSet { shopMoney { amount currencyCode } }
        totalShippingPriceSet { shopMoney { amount currencyCode } }
        totalTaxSet { shopMoney { amount currencyCode } }
        customer {
          id
          displayName
          defaultEmailAddress { emailAddress }
        }
        shippingAddress {
          name
          address1
          address2
          city
          province
          country
          countryCodeV2
          zip
          phone
        }
        lineItems(first: 10) {
          edges {
            node {
              id
              name
              title
              variantTitle
              sku
              quantity
              originalUnitPriceSet { shopMoney { amount currencyCode } }
              variant { id title sku barcode }
            }
          }
        }
        fulfillments {
          id
          status
          createdAt
          trackingInfo { number url company }
        }
        """;

    /// <summary>
    /// Siparişleri oluşturulma tarihine göre (yeniden eskiye) cursor sayfalama ile listeler. Değişkenler: first, after, query.
    /// </summary>
    public const string Orders = $$"""
        query GetOrders($first: Int!, $after: String, $query: String) {
          orders(first: $first, after: $after, query: $query, sortKey: CREATED_AT, reverse: true) {
            nodes {
              {{OrderListFields}}
            }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    private const string OrderFields = """
        id
        name
        createdAt
        processedAt
        cancelledAt
        updatedAt
        displayFulfillmentStatus
        displayFinancialStatus
        currencyCode

        subtotalPriceSet { shopMoney { amount currencyCode } }
        totalPriceSet { shopMoney { amount currencyCode } }
        currentSubtotalPriceSet { shopMoney { amount currencyCode } }
        currentTotalPriceSet { shopMoney { amount currencyCode } }
        totalShippingPriceSet { shopMoney { amount currencyCode } }
        totalTaxSet { shopMoney { amount currencyCode } }

        customer {
          id
          displayName
          defaultEmailAddress { emailAddress }
        }

        shippingAddress {
          name
          address1
          address2
          city
          province
          provinceCode
          country
          countryCodeV2
          zip
          phone
        }

        billingAddress {
          name
          address1
          address2
          city
          province
          provinceCode
          country
          countryCodeV2
          zip
          phone
        }

        lineItems(first: 50) {
          nodes {
            id
            name
            sku
            quantity
            requiresShipping
            originalUnitPriceSet { shopMoney { amount currencyCode } }
            taxLines {
              rate
              title
              channelLiable
              priceSet { shopMoney { amount currencyCode } }
            }
            fulfillmentStatus # (deprecated uyarısı var; ileride FulfillmentOrderLineItem tarafına geçebilirsin)
          }
        }

        shippingLines(first: 50) {
          nodes {
            code
            originalPriceSet { shopMoney { amount currencyCode } }
            taxLines {
              rate
              title
              priceSet { shopMoney { amount currencyCode } }
            }
          }
        }
        """;

    /// <summary>
    /// Sipariş ID'si (GID/sayısal) ise order(id), aksi halde sipariş numarası ile orders(query) sorgusu üretir.
    /// </summary>
    // email/phone alanları Admin API'de kullanımdan kaldırıldı; defaultEmailAddress / defaultPhoneNumber kullanılır.
    private const string CustomerFields = """
        id
        firstName
        lastName
        displayName
        defaultEmailAddress { emailAddress marketingState }
        defaultPhoneNumber { phoneNumber marketingState }
        numberOfOrders
        amountSpent { amount currencyCode }
        createdAt
        updatedAt
        note
        tags
        state
        verifiedEmail
        locale
        defaultAddress {
          name
          address1
          address2
          city
          province
          country
          countryCodeV2
          zip
          phone
        }
        lastOrder { id name createdAt }
        """;

    /// <summary>
    /// Müşterileri güncellenme tarihine göre (yeniden eskiye) cursor sayfalama ile listeler. Değişkenler: first, after, query.
    /// </summary>
    public const string Customers = $$"""
        query GetCustomers($first: Int!, $after: String, $query: String) {
          customers(first: $first, after: $after, query: $query, sortKey: UPDATED_AT, reverse: true) {
            nodes {
              {{CustomerFields}}
            }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    /// <summary>
    /// Tek müşteriyi GID ile getirir. Değişken: id.
    /// </summary>
    public const string CustomerById = $$"""
        query GetCustomer($id: ID!) {
          customer(id: $id) {
            {{CustomerFields}}
          }
        }
        """;

    /// <summary>
    /// Müşteri arama filtresini Shopify söz dizimine çevirir (email:, phone:, first_name:, last_name: + serbest metin).
    /// </summary>
    public static string? BuildCustomerSearchQuery(ShopifyCustomerQuery query)
    {
        var filters = new List<string>();

        if (!string.IsNullOrWhiteSpace(query.Email))
            filters.Add($"email:\"{EscapeSearchValue(query.Email)}\"");

        if (!string.IsNullOrWhiteSpace(query.Phone))
            filters.Add($"phone:\"{EscapeSearchValue(query.Phone)}\"");

        if (!string.IsNullOrWhiteSpace(query.FirstName))
            filters.Add($"first_name:\"{EscapeSearchValue(query.FirstName)}\"");

        if (!string.IsNullOrWhiteSpace(query.LastName))
            filters.Add($"last_name:\"{EscapeSearchValue(query.LastName)}\"");

        if (!string.IsNullOrWhiteSpace(query.Search))
            filters.Add(query.Search.Trim());

        return filters.Count == 0 ? null : string.Join(" AND ", filters);
    }

    private static string EscapeSearchValue(string value) =>
        value.Trim()
             .Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("\"", "\\\"", StringComparison.Ordinal);

    /// <summary>Sitedeki siparişin (<c>ShopifySiteOrder</c>) satırlar dışındaki alanları.</summary>
    private const string SiteOrderFields = """
        id
        name
        createdAt
        processedAt
        cancelledAt
        displayFinancialStatus
        displayFulfillmentStatus
        sourceName
        email
        phone
        note
        taxesIncluded
        paymentGatewayNames
        currencyCode
        currentTotalPriceSet { shopMoney { amount } }
        currentTotalTaxSet { shopMoney { amount } }
        totalShippingPriceSet { shopMoney { amount } }
        shippingAddress { name phone address1 address2 city province countryCodeV2 zip }
        fulfillments { displayStatus trackingInfo { number url company } }
        """;

    /// <summary>
    /// Son değişme tarihine göre (yeniden eskiye) siparişler; satırlar okunmaz (sayfa başına maliyet düşük kalsın). Değişkenler: first,
    /// after, query (<see cref="BuildUpdatedSearchQuery"/>).
    /// </summary>
    public const string SiteOrdersUpdated = $$"""
        query GetUpdatedSiteOrders($first: Int!, $after: String, $query: String) {
          orders(first: $first, after: $after, query: $query, sortKey: UPDATED_AT, reverse: true) {
            nodes {
              {{SiteOrderFields}}
            }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    /// <summary>
    /// Müşterinin sohbette sorduğu sipariş. Müşteri ve varyant kaydı okunmaz (ayrı izin isterler); ad, telefon ve ürün bilgisi
    /// siparişin kendisindedir. Değişken: query.
    /// </summary>
    public const string SiteOrderByNumber = $$"""
        query GetSiteOrder($query: String!) {
          orders(first: 5, query: $query, sortKey: CREATED_AT, reverse: true) {
            nodes {
              {{SiteOrderFields}}
              lineItems(first: 50) {
                nodes {
                  id
                  title
                  variantTitle
                  sku
                  currentQuantity
                  discountedUnitPriceSet { shopMoney { amount } }
                  taxLines { rate }
                  image { url }
                }
              }
            }
          }
        }
        """;

    /// <summary>
    /// Siparişi iptal eder; iptali Shopify sırayla yapar (job). Tutar iade edilmez, stok geri eklenir, müşteriye e-posta gitmez.
    /// <c>refund</c> yeni sürümlerde yerini <c>refundMethod</c>'a bıraktı ama kabul edilir, 2025-04'te ise zorunludur.
    /// Değişkenler: orderId, staffNote.
    /// </summary>
    public const string CancelOrderMutation = """
        mutation CancelSiteOrder($orderId: ID!, $staffNote: String) {
          orderCancel(orderId: $orderId, reason: CUSTOMER, refund: false, restock: true, notifyCustomer: false, staffNote: $staffNote) {
            job { id done }
            orderCancelUserErrors { message code }
          }
        }
        """;

    /// <summary>Bağlantının mağazadaki izinleri.</summary>
    public const string AccessScopes = """
        query GetAccessScopes {
          currentAppInstallation { accessScopes { handle } }
        }
        """;

    /// <summary>Müşterinin yazdığı numara; mağaza numaranın başına "#" koymamış olabilir.</summary>
    public static string BuildOrderNumberSearchQuery(string orderNumber)
    {
        var number = EscapeSearchValue(orderNumber);
        return $"name:\"#{number}\" OR name:\"{number}\"";
    }

    /// <summary>Son değişme tarihi verilen aralıkta (UTC, iki uç dahil) olan siparişler.</summary>
    public static string BuildUpdatedSearchQuery(DateTime fromUtc, DateTime toUtc)
        => $"updated_at:>='{FormatSearchDate(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc))}' AND "
           + $"updated_at:<='{FormatSearchDate(DateTime.SpecifyKind(toUtc, DateTimeKind.Utc))}'";

    public static string BuildOrderByIdQuery(ShopifyOrderQuery query)
    {
        var orderId = query.OrderId?.Replace("\"", "\\\"", StringComparison.Ordinal) ?? string.Empty;

        // Sipariş numaraları küçük olduğundan 8 haneyi aşan sayılar veritabanı ID'si kabul edilir.
        if (orderId.StartsWith("gid://", StringComparison.OrdinalIgnoreCase) ||
            (long.TryParse(orderId, out var parsedId) && parsedId > 99999999))
        {
            var formattedGid = orderId.StartsWith("gid://", StringComparison.OrdinalIgnoreCase)
                ? orderId
                : $"gid://shopify/Order/{orderId}";

            return $$"""
        {
          order(id: "{{formattedGid}}") {
            {{OrderFields}}
          }
        }
        """;
        }

        var searchName = orderId.StartsWith("#", StringComparison.Ordinal) ? orderId : $"#{orderId}";

        return $$"""
    {
      orders(first: 1, query: "name:{{searchName}}") {
        nodes {
          {{OrderFields}}
        }
      }
    }
    """;
    }

    /// <summary>
    /// Sipariş listeleme için Shopify arama söz dizimi üretir; filtreler AND ile bağlanır. Filtre yoksa null döner.
    /// </summary>
    public static string? BuildOrderListSearchQuery(ShopifyOrderListQuery query)
    {
        var filters = new List<string>();

        if (query.StartDate.HasValue)
            filters.Add($"created_at:>='{FormatSearchDate(query.StartDate.Value)}'");

        if (query.EndDate.HasValue)
            filters.Add($"created_at:<='{FormatSearchDate(query.EndDate.Value)}'");

        if (!string.IsNullOrWhiteSpace(query.FinancialStatus))
            filters.Add($"financial_status:{query.FinancialStatus.Trim().ToLowerInvariant()}");

        if (!string.IsNullOrWhiteSpace(query.FulfillmentStatus))
            filters.Add($"fulfillment_status:{query.FulfillmentStatus.Trim().ToLowerInvariant()}");

        if (!string.IsNullOrWhiteSpace(query.Search))
            filters.Add(query.Search.Trim());

        return filters.Count == 0 ? null : string.Join(" AND ", filters);
    }

    // Shopify arama filtreleri tarihi UTC ISO-8601 olarak bekler.
    private static string FormatSearchDate(DateTime value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    /// <summary>
    /// Stok sorgusu için barkod ve ürün kodu (SKU) tam eşleşme filtresi üretir; filtreler OR ile bağlanır.
    /// </summary>
    public static string BuildStockExactSearchQuery(ShopifyStockQuery query)
    {
        var filters = new List<string>();

        if (!string.IsNullOrWhiteSpace(query.Barcode))
            filters.Add($"barcode:{QuoteSearchValue(query.Barcode)}");

        if (!string.IsNullOrWhiteSpace(query.ProductCode))
            filters.Add($"sku:{QuoteSearchValue(query.ProductCode)}");

        return string.Join(" OR ", filters);
    }

    /// <summary>
    /// Ürün kodu model kodu olarak verildiğinde varyant SKU'larını önek ile arar (örn. ABC123 → ABC123-RED-M).
    /// Kod önek aramaya uygun değilse null döner.
    /// </summary>
    public static string? BuildStockPrefixSearchQuery(string? productCode)
    {
        var code = productCode?.Trim();

        // Önek araması tırnaksız yazılmak zorunda; arama söz dizimini bozabilecek kodlarda fallback yapılmaz.
        if (string.IsNullOrEmpty(code) || code.StartsWith('-') || !code.All(IsSafePrefixChar))
            return null;

        return $"sku:{code}*";
    }

    /// <summary>Ürün kodu (varyant SKU) tam eşleşme filtresi.</summary>
    public static string BuildProductSkuSearchQuery(string productCode) =>
        $"sku:{QuoteSearchValue(productCode)}";

    /// <summary>Varyant barkodu tam eşleşme filtresi.</summary>
    public static string BuildProductBarcodeSearchQuery(string barcode) =>
        $"barcode:{QuoteSearchValue(barcode)}";

    /// <summary>
    /// Tarih aralığı filtresini seçilen alana (updated_at / created_at) göre üretir; sınırlar dahildir.
    /// </summary>
    public static string BuildProductDateSearchQuery(ShopifyProductDateRangeQuery query)
    {
        var field = query.DateField == ShopifyProductDateField.Created ? "created_at" : "updated_at";
        var filters = new List<string>();

        if (query.StartDate.HasValue)
            filters.Add($"{field}:>='{FormatSearchDate(query.StartDate.Value)}'");

        if (query.EndDate.HasValue)
            filters.Add($"{field}:<='{FormatSearchDate(query.EndDate.Value)}'");

        return string.Join(" AND ", filters);
    }

    /// <summary>Tarih alanına karşılık gelen ProductSortKeys değeri (en yeni önce sıralanır).</summary>
    public static string ProductSortKey(ShopifyProductDateField dateField) =>
        dateField == ShopifyProductDateField.Created ? "CREATED_AT" : "UPDATED_AT";

    private static bool IsSafePrefixChar(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.';

    // Değer, Shopify arama söz dizimini (boşluk, :, OR vb.) bozmasın diye tırnak içine alınır.
    private static string QuoteSearchValue(string value)
    {
        var escaped = value.Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
