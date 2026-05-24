using System.Collections.Generic;

namespace Application.DTOs.Ai;

// ══════════════════════════════════════════════════════════════════════════════
// AI TOOL ARGUMENTS - OpenAI tool call parametrelerinin deserializasyon modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// AI Provider bağlantı ayarları.
/// </summary>
public sealed class AiProviderSettings
{
    public string? ApiKey { get; set; }
    public string? ApiUrl { get; set; }
    public decimal? Temperature { get; set; }
    public decimal? TopP { get; set; }
}

/// <summary>
/// search_products tool argümanları.
/// </summary>
public sealed class ProductSearchToolArgs
{
    public string? ItemCode { get; set; }
    public string? Barcode { get; set; }
    public string? Name { get; set; }
    public string? Color { get; set; }
    public string? Size { get; set; }
    public string? Category { get; set; }
    public string? ProductUrl { get; set; }
    public int? MaxResults { get; set; }
}

/// <summary>
/// search_products_by_image tool argümanları.
/// </summary>
public sealed class ImageSearchToolArgs
{
    public string? ImageUrl { get; set; }
    public int? MaxResults { get; set; }
    public float? MinSimilarity { get; set; }
}

/// <summary>
/// recommend_similar_products tool argümanları.
/// </summary>
public sealed class RecommendSimilarProductsToolArgs
{
    public string? ItemCode { get; set; }
    public string? Color { get; set; }
    public int? MaxResults { get; set; }
}

/// <summary>
/// add_customer_name tool argümanları.
/// </summary>
public sealed class AddCustomerNameToolArgs
{
    public string? CustomerId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}

/// <summary>
/// update_customer_description tool argümanları.
/// </summary>
public sealed class UpdateCustomerDescriptionToolArgs
{
    public string? TaxNumber { get; set; }
    public string? IdentityNumber { get; set; }
    public string? TaxOfficeCode { get; set; }
    public bool? IsIndividualCustomer { get; set; }
}

/// <summary>
/// add_customer_address tool argümanları.
/// </summary>
public sealed class AddCustomerAddressToolArgs
{
    public string? CustomerId { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? AddressLine { get; set; }
    public string? PostalCode { get; set; }
    public bool? IsDefault { get; set; }
}

/// <summary>
/// add_customer_contact tool argümanları.
/// </summary>
public sealed class AddCustomerContactToolArgs
{
    public string? CustomerId { get; set; }
    public string? Value { get; set; }
    public string? ContactType { get; set; }
    public bool? IsDefault { get; set; }
}

/// <summary>
/// get_customer tool argümanları.
/// </summary>
public sealed class GetCustomerToolArgs
{
    public string? CustomerId { get; set; }
}

/// <summary>
/// create_order tool argümanları.
/// </summary>
public sealed class CreateOrderToolArgs
{
    public string? CustomerId { get; set; }
    public string? PaymentType { get; set; }
    public string? AddressId { get; set; }
    public string? Description { get; set; }
    public string? CurrencyCode { get; set; }
}

/// <summary>
/// add_order_item tool argümanları.
/// </summary>
public sealed class AddOrderItemToolArgs
{
    public string? OrderId { get; set; }
    public string? ProductId { get; set; }
    public string? Barcode { get; set; }
    public int? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? DiscountRate { get; set; }
    public decimal? TaxRate { get; set; }
}

/// <summary>
/// complete_order tool argümanları.
/// </summary>
public sealed class CompleteOrderToolArgs
{
    public string? OrderId { get; set; }
}

/// <summary>
/// remove_order_item tool argümanları.
/// </summary>
public sealed class RemoveOrderItemToolArgs
{
    public string? OrderItemId { get; set; }
}

/// <summary>
/// update_order_item_quantity tool argümanları.
/// </summary>
public sealed class UpdateOrderItemQuantityToolArgs
{
    public string? OrderItemId { get; set; }
    public string? Barcode { get; set; }
    public int? Quantity { get; set; }
}

/// <summary>
/// ticimax_send_order tool argümanları.
/// </summary>
public sealed class TicimaxSendOrderToolArgs
{
    public string? OrderId { get; set; }
}

/// <summary>
/// get_order_details tool argümanları.
/// </summary>
public sealed class GetOrderDetailsToolArgs
{
    public string? TicimaxOrderId { get; set; }
    public string? TicimaxOrderNo { get; set; }
}

/// <summary>
/// process_order tool argümanları.
/// </summary>
public sealed class ProcessOrderToolArgs
{
    public string? ConfirmationText { get; set; }
    public string? PaymentType { get; set; }
    public string? AddressId { get; set; }
    public string? Description { get; set; }
    public string? CurrencyCode { get; set; }
    public List<ProcessOrderItem>? Items { get; set; }
}

/// <summary>
/// process_order içindeki sipariş kalemi.
/// </summary>
public sealed class ProcessOrderItem
{
    public string? ProductId { get; set; }
    public string? Barcode { get; set; }
    public int? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? DiscountRate { get; set; }
    public decimal? TaxRate { get; set; }
}

/// <summary>
/// add_conversation_note tool argümanları.
/// </summary>
public sealed class AddConversationNoteToolArgs
{
    public string? NoteType { get; set; }
    public string? NoteText { get; set; }
    public string? CustomerId { get; set; }
}

/// <summary>
/// escalate_to_human tool argümanları.
/// </summary>
public sealed class EscalateToHumanToolArgs
{
    public string? Reason { get; set; }
}

/// <summary>
/// preview_order tool argümanları.
/// </summary>
public sealed class PreviewOrderToolArgs
{
    public string? PaymentType { get; set; }
    public string? AddressId { get; set; }
    public string? CurrencyCode { get; set; }
    public List<PreviewOrderItem>? Items { get; set; }
}

/// <summary>
/// preview_order içindeki sipariş kalemi.
/// </summary>
public sealed class PreviewOrderItem
{
    public string? ProductId { get; set; }
    public string? Barcode { get; set; }
    public string? Name { get; set; }
    public int? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? DiscountRate { get; set; }
    public decimal? TaxRate { get; set; }
}

/// <summary>
/// trendyol_search_products tool argümanları.
/// </summary>
public sealed class TrendyolProductSearchToolArgs
{
    public string? ProductMainId { get; set; }
    public string? Barcode { get; set; }
    public string? StockCode { get; set; }
    public string? Name { get; set; }
    public int? MaxResults { get; set; }
}
