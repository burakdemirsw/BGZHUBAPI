#nullable enable
using System;
using System.Globalization;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>
/// Shopify siparişinin müşteri / ürün / etiket sorguları, sipariş sayısı ve sitedeki ürünler (Admin GraphQL). Sipariş takip ve iade
/// akışı kullanır (<c>ShopifyOrderDetailService</c>, <c>ShopifySiteProductService</c>).
/// </summary>
internal static class ShopifyOrderDetailQueries
{
    /// <summary>Siparişin müşterisi; müşteri kaydı <c>read_customers</c> ister. Değişken: id.</summary>
    public const string OrderCustomer = """
        query ($id: ID!) {
          order(id: $id) { customer { id } }
        }
        """;

    /// <summary>
    /// Satırların ürün ve varyant kimlikleri (<c>read_products</c>); satır sayısı sipariş okumasıyla (SiteOrderByNumber) aynıdır.
    /// Değişken: id.
    /// </summary>
    public const string OrderLineProducts = """
        query ($id: ID!) {
          order(id: $id) {
            lineItems(first: 50) {
              nodes { id product { id productType } variant { id } }
            }
          }
        }
        """;

    /// <summary>Siparişin etiketleri. Değişken: id.</summary>
    public const string OrderTags = """
        query ($id: ID!) {
          order(id: $id) { tags }
        }
        """;

    /// <summary>Siparişe etiket ekler. Değişkenler: id, tags.</summary>
    public const string TagsAdd = """
        mutation ($id: ID!, $tags: [String!]!) {
          tagsAdd(id: $id, tags: $tags) { userErrors { message } }
        }
        """;

    /// <summary>Siparişten etiket çıkarır. Değişkenler: id, tags.</summary>
    public const string TagsRemove = """
        mutation ($id: ID!, $tags: [String!]!) {
          tagsRemove(id: $id, tags: $tags) { userErrors { message } }
        }
        """;

    /// <summary>Sipariş sayısı; <c>limit: null</c> sayıyı 10.000'de kesmez. Değişken: query.</summary>
    public const string OrdersCount = """
        query ($query: String!) {
          ordersCount(query: $query, limit: null) { count precision }
        }
        """;

    // Ürünün öne çıkan görseli ve ilk 100 varyantı. Sorgu puanı 50 ürünlük sayfada da Shopify'ın sınırının altındadır
    // (Web Sitesi AI Asistanı'nın katalog taraması aynı biçimi okur).
    private const string ProductFields = """
        fragment SiteProduct on Product {
          id
          title
          productType
          status
          onlineStoreUrl
          featuredMedia { preview { image { url } } }
          variants(first: 100) {
            nodes { id title price compareAtPrice availableForSale inventoryQuantity inventoryPolicy }
          }
        }
        """;

    /// <summary>Kimliği verilen ürünler. Değişken: ids.</summary>
    public const string ProductsByIds = $$"""
        query ($ids: [ID!]!) {
          shop { currencyCode }
          nodes(ids: $ids) { ...SiteProduct }
        }
        {{ProductFields}}
        """;

    /// <summary>Ürünler, en son eklenen önce. Değişkenler: first, query.</summary>
    public const string NewestProducts = $$"""
        query ($first: Int!, $query: String!) {
          shop { currencyCode }
          products(first: $first, query: $query, sortKey: CREATED_AT, reverse: true) {
            nodes { ...SiteProduct }
          }
        }
        {{ProductFields}}
        """;

    /// <summary>
    /// Aralıktaki (bitiş hariç) geçerli siparişler: iptal edilen ve ödemesi düşen / süresi dolan sipariş girmez. Ödemesi beklenen
    /// (havale) sipariş girer; ikas'ta da öyledir.
    /// </summary>
    public static string OrderCountSearch(DateTime startUtc, DateTime endUtc)
        => $"created_at:>='{FormatDate(startUtc)}' created_at:<'{FormatDate(endUtc)}' -status:cancelled"
           + " -financial_status:voided -financial_status:expired";

    /// <summary>Satıştaki ürünler; tür verilirse yalnız o türden.</summary>
    public static string ActiveProductSearch(string? productType)
        => string.IsNullOrWhiteSpace(productType)
            ? "status:active"
            : $"status:active product_type:\"{Escape(productType)}\"";

    private static string FormatDate(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string Escape(string value)
        => value.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
