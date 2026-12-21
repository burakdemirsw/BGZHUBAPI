using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;
/// <summary>
/// İkas Admin GraphQL sorgu tanımları. Servis sadece HTTP/akış yönetir; sorgu metni burada yaşar.
/// </summary>
internal static class IkasGraphQlQueries
{
    private const string AddressFields = """
        id
        addressLine1
        addressLine2
        city { id code name }
        company
        country { id code iso2 iso3 name }
        district { id code name }
        firstName
        identityNumber
        isDefault
        lastName
        phone
        postalCode
        region { id name }
        state { id code name }
        taxNumber
        taxOffice
    """;

    private const string StockLocationFields = "listStockLocation { id name type deleted }";

    // Müşteri adresi sipariş adresiyle aynı yapıdadır; ek olarak adres başlığı (title) taşır.
    private const string CustomerAddressFields = $$"""
        title
        {{AddressFields}}
    """;

    private const string CustomerFields = $$"""
        id
        firstName
        lastName
        email
        phone
        note
        accountStatus
        subscriptionStatus
        orderCount
        totalOrderPrice
        isEmailVerified
        isPhoneVerified
        createdAt
        updatedAt
        firstOrderDate
        lastOrderDate
        tagIds
        customerGroupIds
        addresses { {{CustomerAddressFields}} }
    """;

    // searchProducts bazı mağaza uygulamalarında totalCount dolu olsa da data'yı hep boş döndürdüğü için listProduct kullanılır.
    // listProduct'ta tarih argümanı (updatedAt) yoktur; tarih aralığı "-updatedAt" sıralı sayfalardan serviste süzülür.
    public const string ListProductsQuery = $$"""
        query ($id: StringFilterInput, $sku: StringFilterInput, $barcodeList: StringFilterInput, $search: String, $pagination: PaginationInput) {
          listProduct(id: $id, sku: $sku, barcodeList: $barcodeList, search: $search, pagination: $pagination, sort: "-updatedAt") {
            hasNext
            data {
              id
              name
              type
              deleted
              createdAt
              updatedAt
              brand { name }
              categories { name }
              tags { name }
              productVariantTypes { variantTypeId }
              variants {
                id
                sku
                barcodeList
                isActive
                sellIfOutOfStock
                deleted
                prices { sellPrice discountPrice buyPrice currency currencyCode priceListId }
                stocks { stockLocationId stockCount }
                images { imageId order }
                variantValueIds { variantTypeId variantValueId }
              }
            }
          }
          {{StockLocationFields}}
        }
        """;

    // Sitenin satış kanalı (fiyat listesi, depolar) ve görsel adreslerinde geçen mağaza kimliği.
    public const string SiteInfoQuery = """
        query {
          getMerchant { id }
          listSalesChannel { id type deleted priceListId stockLocations { id } }
        }
        """;

    // Sıra eklenme tarihidir: "-updatedAt" ile taranırken güncellenen ürün okunmuş bir sayfaya geçer ve atlanırdı.
    public const string ListSiteProductsQuery = """
        query ($id: StringFilterInput, $pagination: PaginationInput, $withDescription: Boolean!) {
          listProduct(id: $id, pagination: $pagination, sort: "createdAt") {
            hasNext
            data {
              id
              name
              deleted
              description @include(if: $withDescription)
              brand { name }
              categories { id name parentId }
              metaData { slug }
              salesChannels { id status }
              productVariantTypes { variantTypeId }
              variants {
                id
                sku
                barcodeList
                isActive
                sellIfOutOfStock
                deleted
                prices { sellPrice discountPrice currency currencyCode priceListId }
                stocks { stockLocationId stockCount }
                images { imageId isMain isVideo order }
                variantValueIds { variantTypeId variantValueId }
              }
            }
          }
        }
        """;

    /// <summary><see cref="ListSiteProductsQuery"/>, en son eklenen ürün önce (taramada değil, tek sayfalık listede kullanılır).</summary>
    public static readonly string ListNewestSiteProductsQuery =
        ListSiteProductsQuery.Replace("sort: \"createdAt\"", "sort: \"-createdAt\"", StringComparison.Ordinal);

    // listProduct varyant tip/değer adlarını taşımadığı için adlar ayrıca çözülür.
    public const string ListVariantTypesQuery = """
        query ($id: StringFilterInput) {
          listVariantType(id: $id) { id name values { id name } }
        }
        """;

    public const string ListStocksQuery = """
        query ($stockLocationId: StringFilterInput, $pagination: PaginationInput) {
          listProductStockLocation(stockLocationId: $stockLocationId, pagination: $pagination) {
            hasNext
            data { productId variantId stockCount deleted }
          }
        }
        """;

    public const string ListStockLocationsQuery = $$"""
        query {
          {{StockLocationFields}}
        }
        """;

    public const string ListOrderTagsQuery = """
        query {
          listOrderTag {
            id
            name
            deleted
          }
        }
        """;

    public const string SaveStocksMutation = """
        mutation ($input: SaveStockLocationsInput!) {
          saveProductStockLocations(input: $input)
        }
        """;

    public const string SaveVariantPricesMutation = """
        mutation ($input: SaveVariantPricesInput!) {
          saveVariantPrices(input: $input)
        }
        """;

    private const string ShipmentFields = """
            id
            orderNumber
            status
            orderPackageStatus
            orderPackages {
              id
              orderPackageNumber
              orderPackageFulfillStatus
              trackingInfo { cargoCompany trackingNumber trackingLink }
            }
    """;

    public const string FulfillOrderMutation = $$"""
        mutation ($input: FulFillOrderInput!) {
          fulfillOrder(input: $input) {
        {{ShipmentFields}}
          }
        }
        """;

    public const string UpdateOrderPackageStatusMutation = $$"""
        mutation ($input: UpdateOrderPackageStatusInput!) {
          updateOrderPackageStatus(input: $input) {
        {{ShipmentFields}}
          }
        }
        """;

    /// <summary>Bağlantının izinleri ve satış kanalları.</summary>
    public const string OrderSetupQuery = """
        query {
          me { scopes }
          listSalesChannel { id name type deleted paymentGateways { id } }
          listPaymentGateway(pagination: { page: 1, limit: 200 }) { id name paymentMethodType deleted isPassive }
        }
        """;

    public const string ListCountryQuery = """
        query ($iso2: StringFilterInput) {
          listCountry(iso2: $iso2) { id name iso2 iso3 }
        }
        """;

    public const string ListStateQuery = """
        query ($countryId: StringFilterInput!) {
          listState(countryId: $countryId) { id name }
        }
        """;

    public const string ListCityQuery = """
        query ($stateId: StringFilterInput!) {
          listCity(stateId: $stateId) { id name stateId }
        }
        """;

    public const string ListDistrictQuery = """
        query ($cityId: StringFilterInput!) {
          listDistrict(cityId: $cityId) { id name stateId }
        }
        """;

    public const string CreateOrderMutation = """
        mutation ($input: CreateOrderWithTransactionsInput!) {
          createOrderWithTransactions(input: $input) {
            id
            orderNumber
            orderPaymentStatus
            totalFinalPrice
            customerId
            customer { id }
          }
        }
        """;

    public const string CancelOrderLineMutation = """
        mutation ($input: CancelOrderLineInput!) {
          cancelOrderLine(input: $input) { id status }
        }
        """;

    /// <summary>
    /// listOrder'ın süzgeçleri (sayfalama hariç); sipariş listesi ve fatura taraması aynı süzgeçleri kullanır.
    /// </summary>
    private static string BuildListOrderFilters(IkasOrderQuery query)
    {
        var idFilter = query.OrderIds is { Count: > 0 }
            ? BuildStringInFilter("id", query.OrderIds)
            : BuildStringEqFilter("id", query.OrderId);
        var orderTagFilter = BuildStringInFilter("orderTagIds", query.OrderTagIds);
        var orderNumberFilter = string.IsNullOrWhiteSpace(query.OrderNumber) ? string.Empty : $"orderNumber: {{ in: [\"{EscapeString(query.OrderNumber)}\"] }}";
        var customerEmailFilter = string.IsNullOrWhiteSpace(query.CustomerEmail) ? string.Empty : $"customerEmail: {{ in: [\"{EscapeString(query.CustomerEmail)}\"] }}";
        var searchFilter = string.IsNullOrWhiteSpace(query.Search) ? string.Empty : $"search: \"{EscapeString(query.Search.Trim())}\"";

        return string.Join("\n    ", new[]
        {
            idFilter,
            orderNumberFilter,
            customerEmailFilter,
            BuildOrderedAtFilter(query.StartDate, query.EndDate),
            BuildEnumInFilter("orderPackageStatus", query.OrderPackageStatuses),
            BuildEnumInFilter("orderPaymentStatus", query.OrderPaymentStatuses),
            BuildEnumInFilter("status", query.OrderStatuses),
            BuildEnumInFilter("paymentMethodType", query.PaymentMethodTypes),
            BuildEnumInFilter("shippingMethod", query.ShippingMethods),
            orderTagFilter,
            searchFilter
        }.Where(filter => filter.Length > 0));
    }

    /// <summary>
    /// Fatura süzgeci için dönemin hafif taraması: yalnız kimlik, durum ve fatura kimliği okunur (<see cref="IkasInvoiceStatuses"/>).
    /// Sıra sipariş listesiyle aynıdır (<c>-orderedAt</c>).
    /// </summary>
    public static string BuildListOrderInvoiceScanQuery(IkasOrderQuery query) => $$"""
query {
  listOrder(
    {{BuildListOrderFilters(query)}}
    pagination: {
      page: {{query.Page}}
      limit: {{query.Limit}}
    }
    sort: "-orderedAt"
  ) {
    hasNext
    count
    data {
      id
      status
      orderPaymentStatus
      invoices {
        id
      }
    }
  }
}
""";

    /// <summary>
    /// Filtre ve sayfalama bilgisine göre listOrder sorgusunu oluşturur.
    /// </summary>
    public static string BuildListOrderQuery(IkasOrderQuery query)
    {
        return $$"""
query {
  listOrder(
    {{BuildListOrderFilters(query)}}
    pagination: {
      page: {{query.Page}}
      limit: {{query.Limit}}
    }
    sort: "-orderedAt"
  ) {
    hasNext
    page
    limit
    count
    data {
      id
      orderNumber
      status
      cancelReason
      cancelledAt
      createdAt
      orderedAt
      dueDate
      currencyCode
      customerId
      customerOrderCount
      orderPackageStatus
      orderPaymentStatus
      totalFinalPrice
      totalPrice
      netTotalFinalPrice
      paidAt
      deliveredAt
      itemCount
      couponCode
      createdBy
      orderAdjustments {
        name
        type
        amount
        amountType
        campaignType
      }
      taxLines {
        price
        rate
      }
      stockLocation {
        name
      }
      storefront {
        name
      }
      branch {
        name
      }
      staff {
        firstName
        lastName
      }
      customerGroups {
        name
      }
      customerSegments {
        name
      }
      giftCardLines {
        amount
      }
      loyaltyLines {
        amount
      }
      salesChannel {
        id
        name
        type
      }
      shippingMethod
      note
      isGiftPackage
      giftPackageNote
      giftPackageLines {
        isRefunded
        price
        priceListId
        taxValue
      }
      shippingLines {
        finalPrice
        isRefunded
        paymentMethod
        price
        priceListId
        shippingSettingsId
        shippingZoneRateId
        taxValue
        title
        transactionId
      }
      paymentMethods {
        paymentGatewayCode
        paymentGatewayId
        paymentGatewayName
        price
        type
      }
      billingAddress {
        {{AddressFields}}
      }
      shippingAddress {
        {{AddressFields}}
      }
      orderPackages {
        id
        errorMessage
        note
        orderLineItemIds
        orderPackageFulfillStatus
        orderPackageNumber
        sourceId
        stockLocationId
        refundSource
        trackingInfo {
          barcode
          cargoCompany
          cargoCompanyId
          isSendNotification
          trackingLink
          trackingNumber
          shippingLabelImage
        }
      }
      customer {
        id
        email
        firstName
        fullName
        isGuestCheckout
        lastName
        notificationsAccepted
        phone
        preferredLanguage
      }
      orderLineItems {
        id
        quantity
        price
        finalPrice
        taxValue
        status
        statusUpdatedAt
        discount {
          amount
          amountType
          reason
        }
        options {
          name
          values {
            value
          }
        }
        variant {
          id
          productId
          name
          sku
          barcodeList
          taxValue
          variantValues {
            variantTypeName
            variantValueName
          }
          brand {
            name
          }
          prices {
            buyPrice
          }
        }
      }
      invoices {
        id
        appId
        appName
        createdAt
        hasPdf
        invoiceNumber
        storeAppId
        type
      }
      orderTagIds
    }
  }
}
""";
    }

    // Enum değerleri sorguya tırnaksız yazılır; yalnız büyük harf ve alt çizgiden oluşan kodlar kabul edilir.
    private static string BuildEnumInFilter(string fieldName, IReadOnlyList<string>? values)
    {
        if (values is not { Count: > 0 }) return string.Empty;

        var enumValues = values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim().ToUpperInvariant())
            .Where(v => v.All(c => c is (>= 'A' and <= 'Z') or '_'))
            .ToArray();

        return enumValues.Length == 0 ? string.Empty : $"{fieldName}: {{ in: [{string.Join(", ", enumValues)}] }}";
    }

    private static string BuildOrderedAtFilter(DateTime? startDate, DateTime? endDate)
    {
        if (!startDate.HasValue && !endDate.HasValue) return string.Empty;

        var parts = new List<string>(2);
        if (startDate.HasValue) parts.Add($"gte: {new DateTimeOffset(startDate.Value).ToUnixTimeMilliseconds()}");
        if (endDate.HasValue) parts.Add($"lte: {new DateTimeOffset(endDate.Value).ToUnixTimeMilliseconds()}");

        return $"orderedAt: {{ {string.Join(" ", parts)} }}";
    }

    /// <summary>
    /// Filtre ve sayfalama bilgisine göre listCustomer sorgusunu oluşturur; en son güncellenen müşteri önce gelir.
    /// </summary>
    public static string BuildListCustomerQuery(IkasCustomerQuery query)
    {
        var idFilter = BuildStringEqFilter("id", query.CustomerId);
        var emailFilter = BuildStringEqFilter("email", query.Email);
        var phoneFilter = BuildStringInFilter("phone", query.Phones) is { Length: > 0 } phones ? phones : BuildStringEqFilter("phone", query.Phone);
        var searchFilter = string.IsNullOrWhiteSpace(query.Search) ? string.Empty : $"search: \"{EscapeString(query.Search.Trim())}\"";

        return $$"""
query {
  listCustomer(
    {{idFilter}}
    {{emailFilter}}
    {{phoneFilter}}
    {{searchFilter}}
    pagination: {
      page: {{query.Page}}
      limit: {{query.Limit}}
    }
    sort: "-updatedAt"
  ) {
    hasNext
    page
    limit
    count
    data {
      {{CustomerFields}}
    }
  }
}
""";
    }

    private static string BuildStringEqFilter(string fieldName, string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : $"{fieldName}: {{ eq: \"{EscapeString(value.Trim())}\" }}";

    private static string BuildStringInFilter(string fieldName, IReadOnlyCollection<string>? values) =>
        values is not { Count: > 0 }
            ? string.Empty
            : $"{fieldName}: {{ in: [{string.Join(", ", values.Select(value => $"\"{EscapeString(value.Trim())}\""))}] }}";

    private static string EscapeString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("\"", "\\\"", StringComparison.Ordinal);
}
