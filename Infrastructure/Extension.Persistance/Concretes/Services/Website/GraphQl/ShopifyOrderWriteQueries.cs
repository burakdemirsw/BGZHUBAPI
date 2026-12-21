namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>Shopify'da sohbetten sipariş açma sorguları (Admin GraphQL, <c>orderCreate</c>).</summary>
internal static class ShopifyOrderWriteQueries
{
    /// <summary>Bağlantının API sürümünde sipariş açma girdisi var mı (sürümü eski bağlantıda null döner).</summary>
    public const string OrderCreateInputType = """
        query OrderCreateSupport {
          __type(name: "OrderCreateOrderInput") { name }
        }
        """;

    public const string CustomersByContact = """
        query FindOrderCustomer($query: String!) {
          customers(first: 5, query: $query) {
            nodes { id defaultPhoneNumber { phoneNumber } defaultEmailAddress { emailAddress } }
          }
        }
        """;

    public const string CreateOrder = """
        mutation CreateChatOrder($order: OrderCreateOrderInput!, $options: OrderCreateOptionsInput) {
          orderCreate(order: $order, options: $options) {
            order {
              id
              name
              displayFinancialStatus
              customer { id }
              currentTotalPriceSet { shopMoney { amount } }
            }
            userErrors { field message }
          }
        }
        """;

    public const string OrderPaymentState = """
        query GetOrderPaymentState($id: ID!) {
          order(id: $id) { id cancelledAt displayFinancialStatus displayFulfillmentStatus }
        }
        """;
}
