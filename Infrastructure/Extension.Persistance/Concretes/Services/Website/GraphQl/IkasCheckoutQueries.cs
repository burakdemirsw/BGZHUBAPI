namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>ikas'ta yarım kalan ödemeler, kampanya ve kupon sorguları (Admin API v1).</summary>
internal static class IkasCheckoutQueries
{
    private const string CheckoutFields = """
        id
        status
        recoveryStatus
        orderId
        orderedAt
        totalFinalPrice
        createdAt
        updatedAt
        customer { id firstName lastName email phone }
        shippingAddress { firstName lastName phone }
        billingAddress { firstName lastName phone }
        cart { currencyCode lastActivityDate storefrontRouting { domain path } }
        """;

    /// <summary>Son hareketi aralıkta olan, siparişe dönüşmemiş ödemeler.</summary>
    public const string AbandonedCheckouts = $$"""
        query ($lastActivityDate: DateFilterInput, $pagination: PaginationInput) {
          listAbandonedCheckouts(input: { recoveryStatus: NOT_RECOVERED }, lastActivityDate: $lastActivityDate, pagination: $pagination) {
            hasNext
            data { {{CheckoutFields}} }
          }
        }
        """;

    /// <summary>Durum süzgeci yoktur: bu arada siparişe dönüşen ödeme de görülmelidir.</summary>
    public const string CheckoutById = $$"""
        query ($id: String!) {
          listAbandonedCheckouts(input: {}, id: { eq: $id }) {
            hasNext
            data { {{CheckoutFields}} }
          }
        }
        """;

    public const string OrdersByCustomerId = """
        query ($value: String!, $after: Timestamp!) {
          listOrder(customerId: { eq: $value }, orderedAt: { gt: $after }, pagination: { page: 1, limit: 50 }) {
            data { id status orderPaymentStatus }
          }
        }
        """;

    public const string OrdersByCustomerEmail = """
        query ($value: String!, $after: Timestamp!) {
          listOrder(customerEmail: { eq: $value }, orderedAt: { gt: $after }, pagination: { page: 1, limit: 50 }) {
            data { id status orderPaymentStatus }
          }
        }
        """;

    public const string CustomerSmsConsent = """
        query ($id: String!) {
          listCustomer(id: { eq: $id }) { data { id smsSubscriptionStatus } }
        }
        """;

    public const string StoreDomains = """
        query {
          listStorefront { deleted domains { name isDefault deleted } }
        }
        """;

    public const string Categories = "query { listCategory { id name parentId deleted } }";

    public const string Brands = "query { listProductBrand { id name deleted } }";

    private const string CampaignFields = """
        id
        title
        type
        deleted
        hasCoupon
        canCombineWithOtherCampaigns
        includeDiscountedProducts
        isFreeShipping
        dateRange { start end }
        fixedDiscount { amount priceRange { min } filters { type idList } }
        """;

    public const string CampaignsByTitle = $$"""
        query ($search: String!) {
          listCampaign(search: $search, hasCoupon: { eq: true }, pagination: { page: 1, limit: 50 }) {
            data { {{CampaignFields}} }
          }
        }
        """;

    /// <summary>Kampanya açma: v1'de <c>saveCampaign</c>, v2'de <c>createCampaign</c>; girdi alanları aynıdır.</summary>
    public static string CreateCampaign(bool isV2) => isV2
        ? $$"""
          mutation ($input: CreateCampaignInput!) {
            createCampaign(input: $input) { {{CampaignFields}} }
          }
          """
        : $$"""
          mutation ($input: CampaignInput!) {
            saveCampaign(input: $input) { {{CampaignFields}} }
          }
          """;

    /// <summary>Kampanyaya kupon ekleme: v1'de <c>campaignAddCoupons</c>, v2'de <c>addCouponsToCampaign</c>; girdi alanları aynıdır.</summary>
    public static string AddCoupons(bool isV2) => isV2
        ? """
          mutation ($input: AddCouponsToCampaignInput!) {
            addCouponsToCampaign(input: $input) { id code applicableCustomerId usageLimit }
          }
          """
        : """
          mutation ($input: AddCouponsInput!) {
            campaignAddCoupons(input: $input) { id code applicableCustomerId usageLimit }
          }
          """;

    public const string DeleteCampaign = """
        mutation ($id: String!) {
          deleteCampaignList(idList: [$id])
        }
        """;
}
