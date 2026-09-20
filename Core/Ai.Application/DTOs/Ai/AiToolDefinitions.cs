using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;

namespace Ai.Application.DTOs.Ai;

/// <summary>
/// AI Chat tool tanımları ve sabit isimleri. OpenAI function calling şemasını içerir.
/// </summary>
public static class AiToolDefinitions
{
    // ══════════════════════════════════════════════════════════════════════════════
    // TOOL NAME CONSTANTS
    // ══════════════════════════════════════════════════════════════════════════════

    public const string ProductSearch = "search_products";
    public const string RecommendSimilarProducts = "recommend_similar_products";
    public const string ImageSearch = "search_products_by_image";
    public const string AddCustomerName = "add_customer_name";
    public const string AddCustomerAddress = "add_customer_address";
    public const string GetCustomer = "get_customer";
    public const string CreateOrder = "create_order";
    public const string AddOrderItem = "add_order_item";
    public const string CompleteOrder = "complete_order";
    public const string TicimaxSendOrder = "ticimax_send_order";
    public const string AddConversationNote = "add_conversation_note";
    public const string AddCustomerContact = "add_customer_contact";
    public const string RemoveOrderItem = "remove_order_item";
    public const string UpdateOrderItemQuantity = "update_order_item_quantity";
    public const string ProcessOrder = "process_order";
    public const string GetOrderDetails = "get_order_details";
    public const string EscalateToHuman = "escalate_to_human";
    public const string UpdateCustomerDescription = "update_customer_description";
    public const string PreviewOrder = "preview_order";
    public const string TrendyolProductSearch = "trendyol_search_products";
    public const string GetNebimOrder = "get_nebim_order";

    // ══════════════════════════════════════════════════════════════════════════════
    // INTEGRATION CONSTANTS
    // ══════════════════════════════════════════════════════════════════════════════

    public const string IntegrationTicimax = "Ticimax";
    public const string IntegrationIkas = "İkas";
    public const string IntegrationTrendyol = "Trendyol";

    /// <summary>
    /// Ticimax entegrasyonuna özel tool isimleri.
    /// Tüm mevcut toollar Ticimax entegrasyonu için yazılmıştır.
    /// </summary>
    private static readonly HashSet<string> TicimaxOnlyTools =
    [
        ProductSearch,
        RecommendSimilarProducts,
        ImageSearch,
        AddCustomerName,
        AddCustomerAddress,
        GetCustomer,
        CreateOrder,
        AddOrderItem,
        CompleteOrder,
        TicimaxSendOrder,
        AddConversationNote,
        AddCustomerContact,
        RemoveOrderItem,
        UpdateOrderItemQuantity,
        ProcessOrder,
        GetOrderDetails,
        EscalateToHuman,
        UpdateCustomerDescription,
        PreviewOrder
    ];

    /// <summary>
    /// Trendyol entegrasyonuna özel tool isimleri.
    /// </summary>
    private static readonly HashSet<string> TrendyolOnlyTools =
    [
        TrendyolProductSearch,
        AddCustomerName,
        AddCustomerAddress,
        GetCustomer,
        AddConversationNote,
        AddCustomerContact,
        EscalateToHuman,
        UpdateCustomerDescription
    ];

    // ══════════════════════════════════════════════════════════════════════════════
    // TOOL DEFINITIONS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Integration tipine göre uygun tool tanımlarını döner.
    /// Ticimax: Ticimax toolları, Trendyol: Trendyol toolları.
    /// integrationDescription null ise yalnızca ortak toollar döner.
    /// </summary>
    public static List<OpenAiTool> GetByIntegration(string? integrationDescription)
    {
        var all = GetAll();

        if (string.Equals(integrationDescription, IntegrationTicimax, StringComparison.OrdinalIgnoreCase))
            return all.Where(t => !TrendyolOnlyTools.Contains(t.Name!)).ToList();

        if (string.Equals(integrationDescription, IntegrationTrendyol, StringComparison.OrdinalIgnoreCase))
            return all.Where(t => !TicimaxOnlyTools.Contains(t.Name!)).ToList();

        return all.Where(t => !TicimaxOnlyTools.Contains(t.Name!) && !TrendyolOnlyTools.Contains(t.Name!)).ToList();
    }

    /// <summary>
    /// OpenAI function calling için tüm tool tanımlarını döner.
    /// </summary>
    public static List<OpenAiTool> GetAll()
    {
        return
        [
            new OpenAiTool
            {
                Type = "function",
                Name = ProductSearch,
                Description = "Searches the product catalog. Performs exact matching on ItemCode or Barcode, content search on Name, Color, Category and ProductUrl, and exact matching on Size. At least one search criterion is required. Also use this tool when the customer asks about a product and wants to see its image/photo; the search results include product image files.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["item_code"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Unique stock code (ItemCode) of the product. Exact match is performed. Case-insensitive. Örn: ABC123, ELB-2024-001. If multiple variants exist, variant-level search is performed instead of the main product."
                        },

                        ["barcode"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Barcode number (EAN/UPC) of the product. Exact match is performed. Usually numeric and represents a single product. Örn: 8681234567890. This is a priority search parameter."
                        },

                        ["name"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Product name or title. Partial matching (LIKE) is used. Tolerant of user typos. Örn: 'siyah elbise', 'oversize gömlek', 'spor ayakkabı'. AND logic is preferred for multiple keywords."
                        },

                        ["color"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Color of the product. Filtered with partial matching (LIKE). Can contain multiple colors. Örn: Siyah, Beyaz, Kırmızı, Lacivert, Haki, Bej. Close color matches (örn: 'koyu yeşil' → 'haki') may be supported."
                        },

                        ["size"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Product size. Exact match is performed. Both letter and number formats are supported. Örn: S, M, L, XL, XXL, 36, 38, 40, 42. Used for variant-level filtering."
                        },

                        ["category"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Product category. Works with partial matching (LIKE). Subcategory matches are also included. Örn: Elbise, Abiye Elbise, Günlük Elbise, Ayakkabı, Sneaker, Çanta, T-Shirt, Gömlek. Suitable for hierarchical filtering."
                        },

                        ["product_url"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Website link of the product. Used when the user sends a direct link. Product slug or ID is parsed from the URL for searching. Örn: https://site.com/siyah-elbise-123"
                        },

                        ["max_results"] = new OpenAiPropertyDefinition
                        {
                            Type = "integer",
                            Description = "Maximum number of products to return. Default: 10. Generally recommended between 1-50 for performance. Large values may increase system load."
                        }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = RecommendSimilarProducts,
                Description = "Recommends similar products to the customer. Takes the reference product's item_code and color as parameters, searches products by color, excludes the reference product from results, and presents the rest as recommendations. Only in-stock products are returned. Örnek: Bu ürünün benzeri var mı / önerebilceğiniz başka bir ürün var mı",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["item_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Stock code of the reference product. This product is excluded from results." },
                        ["color"] = new OpenAiPropertyDefinition { Type = "string", Description = "Color to search for. The reference product's color should be provided." },
                        ["max_results"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Maximum number of recommendations (default: 50)" }
                    },
                    Required = ["item_code", "color"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = ImageSearch,
                Description = "Used when the customer shares a product image or product image url . The image is automatically retrieved from the conversation, do not send image_url parameter. Finds similar products using AI visual embedding technology.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["max_results"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Maximum number of results (default: 10)" },
                        ["min_similarity"] = new OpenAiPropertyDefinition { Type = "number", Description = "Minimum similarity score between 0-1 (default: 0.7). Higher values return fewer but more similar results." }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerName,
                Description = "Adds first and last name information to an existing customer. The customer must already be registered in the system.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["first_name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Customer's first name" },
                        ["last_name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Customer's last name (optional)" }
                    },
                    Required = ["first_name"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerAddress,
                Description = "Adds a delivery address to the customer. Takes city and district names and automatically converts them to IDs.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["city"] = new OpenAiPropertyDefinition { Type = "string", Description = "City/Province name" },
                        ["district"] = new OpenAiPropertyDefinition { Type = "string", Description = "District name (optional)" },
                        ["address_line"] = new OpenAiPropertyDefinition { Type = "string", Description = "Full address" },
                        ["postal_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Postal code (default: 34000)" },
                        ["is_default"] = new OpenAiPropertyDefinition { Type = "boolean", Description = "Is this the default address? (default: true)" }
                    },
                    Required = ["city", "district", "address_line"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerContact,
                Description = "Adds contact information (phone or email) to the customer. Contact type is automatically determined.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["value"] = new OpenAiPropertyDefinition { Type = "string", Description = "Phone number or email address" },
                        ["contact_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Contact type: 'telefon' or 'email' (optional)" },
                        ["is_default"] = new OpenAiPropertyDefinition { Type = "boolean", Description = "Is this the default contact? (default: false)" }
                    },
                    Required = ["value"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = GetCustomer,
                Description = "Retrieves customer information along with all related data. Customer ID is automatically obtained from the conversation.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>(),
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = CreateOrder,
                Description = "Creates a new order header. Order status is automatically set to 'Sipariş Alındı'. Before calling this tool, order confirmation must be obtained from the customer and a note of type ORDER_CONFIRMED must be saved via add_conversation_note.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["payment_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Payment type (default: kapida)", Enum = ["havale", "kapida"] },
                        ["address_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Delivery address ID (GUID format, optional)" },
                        ["description"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order note (optional)" },
                        ["currency_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Currency code (default: TRY)" }
                    },
                    Required = ["payment_type"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddOrderItem,
                Description = "Adds a product to the order.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order ID (GUID format)" },
                        ["product_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product ID (GUID format)" },
                        ["barcode"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product barcode (required for stock check, obtained from search_products results)" },
                        ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Quantity (default: 1)" },
                        ["unit_price"] = new OpenAiPropertyDefinition { Type = "number", Description = "Unit price" },
                        ["discount_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "Discount rate % (default: 0)" },
                        ["tax_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "VAT rate % (default: 0)" }
                    },
                    Required = ["order_id", "product_id", "barcode", "unit_price"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = CompleteOrder,
                Description = "Completes the order (sets IsCompleted = true).",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order ID to complete (GUID format)" }
                    },
                    Required = ["order_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = RemoveOrderItem,
                Description = "Removes a product item from the cart (order). Used when the customer indicates they do not want the product.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_item_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order item ID to remove (GUID format)" }
                    },
                    Required = ["order_item_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = UpdateOrderItemQuantity,
                Description = "Updates the quantity of a product in the cart. Price, discount, and tax totals are automatically recalculated.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_item_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order item ID to update (GUID format)" },
                        ["barcode"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product barcode (required for stock check)" },
                        ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "New quantity (1 or greater)" }
                    },
                    Required = ["order_item_id", "barcode", "quantity"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = TicimaxSendOrder,
                Description = "Sends the order to the Ticimax e-commerce system. If the customer does not exist in Ticimax, they are automatically created.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order ID (GUID format)" }
                    },
                    Required = ["order_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = ProcessOrder,
                Description = "Executes the entire order flow in a single step when the customer confirms the order: saves confirmation note, creates order, adds items, completes and sends to Ticimax. Use after the customer gives confirmation.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["confirmation_text"] = new OpenAiPropertyDefinition { Type = "string", Description = "Customer's order confirmation text (the confirmation sentence written by the customer)" },
                        ["payment_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Payment type", Enum = ["havale", "kapida"] },
                        ["address_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Delivery address ID (optional, default address is used if not provided)" },
                        ["description"] = new OpenAiPropertyDefinition { Type = "string", Description = "Order note (optional)" },
                        ["currency_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Currency (default: TRY)" },
                        ["items"] = new OpenAiPropertyDefinition
                        {
                            Type = "array",
                            Description = "List of order items",
                            Items = new OpenAiPropertyDefinition
                            {
                                Type = "object",
                                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                                {
                                    ["product_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product ID (GUID format)" },
                                    ["barcode"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product barcode (required for stock check, obtained from search_products results)" },
                                    ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Quantity (default: 1)" },
                                    ["unit_price"] = new OpenAiPropertyDefinition { Type = "number", Description = "Unit price" },
                                    ["discount_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "Discount rate % (default: 0)" },
                                    ["tax_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "VAT rate % (default: 0)" }
                                },
                                Required = ["product_id", "barcode", "unit_price"]
                            }
                        }
                    },
                    Required = ["confirmation_text", "payment_type", "items"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = GetOrderDetails,
                Description = "Retrieves full details of a previously created order in Ticimax. Returns order status, product list, payment info, cargo tracking number/link, delivery and billing addresses, invoice info, campaigns, gift package/voucher info, amounts (total, VAT, discount, shipping, cost), customer info (name, email), order source and marketplace details. Queried by either Ticimax order ID or order number.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["ticimax_order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ticimax order ID (numeric)" },
                        ["ticimax_order_no"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ticimax order number (string format, örn: S-2024-00123)" }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddConversationNote,
                Description = "Saves important information received from the customer to conversation notes.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["note_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Note type: CUSTOMER_NAME, ADDRESS, CONTACT, PAYMENT, ORDER_CONFIRMED, CUSTOMER LIKED PRODUCT", Enum = ["CUSTOMER_NAME", "ADDRESS", "CONTACT", "PAYMENT", "ORDER_CONFIRMED", "CUSTOMER LIKED PRODUCT"] },
                        ["note_text"] = new OpenAiPropertyDefinition { Type = "string", Description = "Information to save" }
                    },
                    Required = ["note_type", "note_text"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = UpdateCustomerDescription,
                Description = "Updates the customer's billing/tax information (TaxNumber, IdentityNumber, TaxOfficeCode, IsIndividualCustomer). Use when the customer provides tax number, identity number, tax office, or indicates whether they are an individual or corporate customer. At least one field must be provided.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["tax_number"] = new OpenAiPropertyDefinition { Type = "string", Description = "Customer's tax number (Vergi Numarası). Usually 10 digits for corporate customers." },
                        ["identity_number"] = new OpenAiPropertyDefinition { Type = "string", Description = "Customer's identity number (TC Kimlik No). 11 digits for individual customers." },
                        ["tax_office_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Tax office code or name (Vergi Dairesi). Örn: Kadıköy, Beyoğlu, Ümraniye." },
                        ["is_individual_customer"] = new OpenAiPropertyDefinition { Type = "boolean", Description = "True if individual customer (bireysel), false if corporate (kurumsal). Determined from context: if customer provides TC Kimlik No → true, if Vergi No → false." }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = PreviewOrder,
                Description = "Generates a detailed order summary for the customer to review BEFORE placing the order. This tool MUST be called before process_order or create_order. It validates stock availability, calculates totals, and returns a formatted summary including: customer info (name, phone, email), product names, quantities, unit prices, line totals, payment type, delivery address, and grand total. The customer MUST explicitly confirm this summary before the order can be processed. Never skip this step.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["payment_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Payment type", Enum = ["havale", "kapida"] },
                        ["address_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Delivery address ID (optional, default address is used if not provided)" },
                        ["currency_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Currency (default: TRY)" },
                        ["items"] = new OpenAiPropertyDefinition
                        {
                            Type = "array",
                            Description = "List of items to preview",
                            Items = new OpenAiPropertyDefinition
                            {
                                Type = "object",
                                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                                {
                                    ["product_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product ID (GUID format)" },
                                    ["barcode"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product barcode (required for stock check)" },
                                    ["name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Product name (for display)" },
                                    ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Quantity (default: 1)" },
                                    ["unit_price"] = new OpenAiPropertyDefinition { Type = "number", Description = "Unit price" },
                                    ["discount_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "Discount rate % (default: 0)" },
                                    ["tax_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "VAT rate % (default: 0)" }
                                },
                                Required = ["product_id", "barcode", "unit_price"]
                            }
                        }
                    },
                    Required = ["payment_type", "items"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = EscalateToHuman,
                Description = "Escalates the conversation to a human agent when the customer wants to speak with a sales representative or when a situation arises that AI cannot resolve. The customer is notified that the conversation has been transferred.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["reason"] = new OpenAiPropertyDefinition { Type = "string", Description = "Escalation reason (optional). Explains why the conversation is being transferred to a human." }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = TrendyolProductSearch,
                Description = "Searches Trendyol marketplace products. Filters by ProductMainId (exact match), Barcode, StockCode, or product name (partial match in Title). ProductMainId groups all variants (color/size) of the same product. At least one search criterion is required. Returns product details including price, stock, images, and variant info.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["product_main_id"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Trendyol ProductMainId - groups all variants (sizes, colors) of the same product. Exact match. Use this to find all variants of a product."
                        },
                        ["barcode"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Product barcode (EAN/UPC). Exact match. Identifies a single variant."
                        },
                        ["stock_code"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Seller's stock code. Exact match."
                        },
                        ["name"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Product name/title to search. Partial match on Trendyol product title. E.g. 'siyah elbise', 'oversize gömlek'."
                        },
                        ["max_results"] = new OpenAiPropertyDefinition
                        {
                            Type = "integer",
                            Description = "Maximum number of products to return (default: 10, max: 50)."
                        }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = GetNebimOrder,
                Description = "Nebim ERP'den sipariş bilgisini getirir. Kullanıcı bir sipariş veya belge numarası verdiğinde (örn: 'X12345 numaralı siparişim ne durumda?') bu tool'u çağır. 'search' parametresi hem OrderNumber hem DocumentNumber ile eşleşir. Dönen alanlar: NebimOrderNumber, OrderDate, OrderTime, CurrAccCode, CurrAccDescription (müşteri adı). Cevabı kullanıcıya sade ve doğal dilde ver; teknik alan isimlerini gösterme.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["search"] = new OpenAiPropertyDefinition
                        {
                            Type = "string",
                            Description = "Kullanıcının verdiği sipariş numarası veya belge numarası. Örn: 'X12345', '123456'. Boşluk veya ek karakter olmadan iletilmeli."
                        }
                    },
                    Required = ["search"]
                }
            }
        ];
    }
}
