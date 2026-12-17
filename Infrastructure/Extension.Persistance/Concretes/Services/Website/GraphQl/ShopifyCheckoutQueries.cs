#nullable enable
using System;
using System.Globalization;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>Shopify'da yarım kalan ödemeler ve indirim kodu sorguları (Admin GraphQL).</summary>
internal static class ShopifyCheckoutQueries
{
    /// <summary>
    /// <c>abandonedCheckoutUrl</c> yalnız tek kayıt okunurken istenir: özel uygulamalarda 1 Ocak 2027'den sonra korumalı müşteri
    /// bilgisi izni ister, izin yoksa bütün sorgu hata verir.
    /// </summary>
    private static string CheckoutFields(bool withUrl) => $$"""
        id
        name
        createdAt
        completedAt
        {{(withUrl ? "abandonedCheckoutUrl" : string.Empty)}}
        totalPriceSet { shopMoney { amount currencyCode } }
        customer { id firstName lastName defaultEmailAddress { emailAddress } defaultPhoneNumber { phoneNumber } }
        shippingAddress { name phone }
        billingAddress { name phone }
        """;

    public static readonly string AbandonedCheckouts = $$"""
        query ($first: Int!, $after: String, $query: String!) {
          abandonedCheckouts(first: $first, after: $after, query: $query, sortKey: CREATED_AT, reverse: true) {
            nodes { {{CheckoutFields(withUrl: false)}} }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    public static string CheckoutById(bool withUrl) => $$"""
        query ($query: String!) {
          abandonedCheckouts(first: 1, query: $query) {
            nodes { {{CheckoutFields(withUrl)}} }
          }
        }
        """;

    public const string Orders = """
        query ($query: String!) {
          orders(first: 20, query: $query) { nodes { id cancelledAt } }
        }
        """;

    // marketingState CustomerPhoneNumber'da kullanımdan kalkıyor; bağlantıların sürümü farklı olduğu için öteki müşteri sorgularıyla aynı alan okunur.
    public const string CustomerSmsConsent = """
        query ($id: ID!) {
          customer(id: $id) { id defaultPhoneNumber { marketingState } }
        }
        """;

    public const string StoreUrl = "query { shop { primaryDomain { url } } }";

    public const string Collections = """
        query ($first: Int!, $after: String) {
          collections(first: $first, after: $after, sortKey: TITLE) {
            nodes { id title }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    private const string DiscountResult = """
        codeDiscountNode {
          id
          codeDiscount {
            ... on DiscountCodeBasic {
              codes(first: 1) { nodes { code } }
              customerGets {
                value {
                  ... on DiscountPercentage { percentage }
                  ... on DiscountAmount { amount { amount } }
                }
              }
            }
          }
        }
        userErrors { field message }
        """;

    public static readonly string CreateDiscount = $$"""
        mutation ($input: DiscountCodeBasicInput!) {
          discountCodeBasicCreate(basicCodeDiscount: $input) { {{DiscountResult}} }
        }
        """;

    public const string DeleteDiscount = """
        mutation ($id: ID!) {
          discountCodeDelete(id: $id) { deletedCodeDiscountId userErrors { message } }
        }
        """;

    /// <summary>Yarım kalan ödemeler: açık, geri kazanılmamış, aralıkta başlamış.</summary>
    public static string AbandonedSearch(DateTime startUtc, DateTime endUtc)
        => $"status:open recovery_state:not_recovered created_at:>='{FormatDate(startUtc)}' created_at:<='{FormatDate(endUtc)}'";

    public static string IdSearch(string id) => $"id:{id}";

    /// <summary>Müşterinin (kimliği yoksa e-postasının) verilen andan sonraki siparişleri.</summary>
    public static string OrdersAfterSearch(string? customerId, string? email, DateTime afterUtc)
        => (customerId is not null ? $"customer_id:{customerId}" : $"email:\"{Escape(email!)}\"") + $" created_at:>'{FormatDate(afterUtc)}'";

    private static string FormatDate(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string Escape(string value) => value.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
