using System.Collections.Generic;
using Application.Services;

namespace Application.DTOs.Ai;

/// <summary>
/// AI Chat tool tanımları ve sabit isimleri. OpenAI function calling şemasını içerir.
/// </summary>
public static class AiToolDefinitions
{
    // ══════════════════════════════════════════════════════════════════════════════
    // TOOL NAME CONSTANTS
    // ══════════════════════════════════════════════════════════════════════════════

    public const string ProductSearch = "search_products";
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

    // ══════════════════════════════════════════════════════════════════════════════
    // TOOL DEFINITIONS
    // ══════════════════════════════════════════════════════════════════════════════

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
                Description = "Ürün kataloğunda arama yapar. ItemCode veya Barcode ile birebir eşleşme, Name, Color, Category ve ProductUrl ile içerik araması, Size ile tam eşleşme yapılır. En az bir arama kriteri gereklidir.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["item_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün stok kodu (tam eşleşme)" },
                        ["barcode"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün barkodu (tam eşleşme)" },
                        ["name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün adı (içerik araması - LIKE)" },
                        ["color"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün rengi (içerik araması - LIKE). Örn: Kırmızı, Mavi, Siyah" },
                        ["size"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün bedeni (tam eşleşme). Örn: S, M, L, XL, 38, 40, 42" },
                        ["category"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün kategorisi (içerik araması - LIKE). Örn: Elbise, Ayakkabı, Çanta,T-Shirt,Gömlek" },
                        ["product_url"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün URL'i (içerik araması - LIKE). Müşteri link paylaştığında kullanılır." },
                        ["max_results"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Maksimum sonuç sayısı (varsayılan: 10)" }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = ImageSearch,
                Description = "Resim URL'i kullanarak görsel benzerlik ile ürün arar. Müşteri bir ürün resmi paylaştığında bu tool kullanılır. AI görsel embedding teknolojisi ile benzer ürünleri bulur.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["image_url"] = new OpenAiPropertyDefinition { Type = "string", Description = "Aranacak ürünün resim URL'i. Müşterinin paylaştığı görsel linki." },
                        ["max_results"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Maksimum sonuç sayısı (varsayılan: 10)" },
                        ["min_similarity"] = new OpenAiPropertyDefinition { Type = "number", Description = "Minimum benzerlik skoru 0-1 arası (varsayılan: 0.7). Daha yüksek değer daha az ama daha benzer sonuçlar döner." }
                    },
                    Required = ["image_url"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerName,
                Description = "Mevcut müşteriye ad-soyad bilgisi ekler. Müşteri zaten sistemde kayıtlı olmalıdır.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["first_name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Müşterinin adı" },
                        ["last_name"] = new OpenAiPropertyDefinition { Type = "string", Description = "Müşterinin soyadı (opsiyonel)" }
                    },
                    Required = ["first_name"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerAddress,
                Description = "Müşteriye teslimat adresi ekler. Şehir ve ilçe isimlerini alır ve otomatik olarak ID'lere dönüştürür.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["city"] = new OpenAiPropertyDefinition { Type = "string", Description = "Şehir/İl adı" },
                        ["district"] = new OpenAiPropertyDefinition { Type = "string", Description = "İlçe adı (opsiyonel)" },
                        ["address_line"] = new OpenAiPropertyDefinition { Type = "string", Description = "Açık adres" },
                        ["postal_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Posta kodu (varsayılan: 34000)" },
                        ["is_default"] = new OpenAiPropertyDefinition { Type = "boolean", Description = "Varsayılan adres mi? (varsayılan: true)" }
                    },
                    Required = ["city", "district", "address_line"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddCustomerContact,
                Description = "Müşteriye iletişim bilgisi (telefon veya e-posta) ekler. Contact tipi otomatik olarak belirlenir.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["value"] = new OpenAiPropertyDefinition { Type = "string", Description = "Telefon numarası veya e-posta adresi" },
                        ["contact_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "İletişim tipi: 'telefon' veya 'email' (opsiyonel)" },
                        ["is_default"] = new OpenAiPropertyDefinition { Type = "boolean", Description = "Varsayılan iletişim bilgisi mi? (varsayılan: false)" }
                    },
                    Required = ["value"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = GetCustomer,
                Description = "Müşteri bilgilerini tüm ilişkili verilerle birlikte getirir. Müşteri ID otomatik olarak konuşmadan alınır.",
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
                Description = "Yeni sipariş başlığı oluşturur. Sipariş durumu otomatik olarak 'Sipariş Alındı' olarak ayarlanır. Bu tool'u çağırmadan önce müşteriden sipariş onayı alınmalı ve add_conversation_note ile ORDER_CONFIRMED tipi not kaydedilmelidir.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["payment_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ödeme tipi (varsayılan: kapida)", Enum = ["havale", "kapida"] },
                        ["address_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Teslimat adresi ID'si (GUID formatında, opsiyonel)" },
                        ["description"] = new OpenAiPropertyDefinition { Type = "string", Description = "Sipariş notu (opsiyonel)" },
                        ["currency_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Para birimi kodu (varsayılan: TRY)" }
                    },
                    Required = ["payment_type"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddOrderItem,
                Description = "Siparişe ürün ekler.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Sipariş ID'si (GUID formatında)" },
                        ["product_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün ID'si (GUID formatında)" },
                        ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Adet (varsayılan: 1)" },
                        ["unit_price"] = new OpenAiPropertyDefinition { Type = "number", Description = "Birim fiyat" },
                        ["discount_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "İndirim oranı % (varsayılan: 0)" },
                        ["tax_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "KDV oranı % (varsayılan: 0)" }
                    },
                    Required = ["order_id", "product_id", "unit_price"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = CompleteOrder,
                Description = "Siparişi tamamlar (IsCompleted = true yapar).",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Tamamlanacak sipariş ID'si (GUID formatında)" }
                    },
                    Required = ["order_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = RemoveOrderItem,
                Description = "Sepetten (siparişten) bir ürün kalemini siler. Müşteri ürünü istemediğini belirttiğinde kullanılır.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_item_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Silinecek sipariş kalemi ID'si (GUID formatında)" }
                    },
                    Required = ["order_item_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = UpdateOrderItemQuantity,
                Description = "Sepetteki bir ürünün adedini günceller. Fiyat, indirim ve vergi toplamları otomatik yeniden hesaplanır.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_item_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Güncellenecek sipariş kalemi ID'si (GUID formatında)" },
                        ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Yeni adet (1 veya daha büyük)" }
                    },
                    Required = ["order_item_id", "quantity"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = TicimaxSendOrder,
                Description = "Siparişi Ticimax e-ticaret sistemine gönderir. Müşteri Ticimax'te yoksa otomatik olarak oluşturulur.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Sipariş ID'si (GUID formatında)" }
                    },
                    Required = ["order_id"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = ProcessOrder,
                Description = "Müşteri siparişi onayladığında tüm sipariş akışını tek adımda gerçekleştirir: onay notu kaydeder, sipariş oluşturur, ürünleri ekler, tamamlar ve Ticimax'e gönderir. Müşterinin onay verdikten sonra kullan.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["confirmation_text"] = new OpenAiPropertyDefinition { Type = "string", Description = "Müşterinin sipariş onay metni (müşterinin yazdığı onay cümlesi)" },
                        ["payment_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ödeme tipi", Enum = ["havale", "kapida"] },
                        ["address_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Teslimat adresi ID'si (opsiyonel, yoksa varsayılan adres kullanılır)" },
                        ["description"] = new OpenAiPropertyDefinition { Type = "string", Description = "Sipariş notu (opsiyonel)" },
                        ["currency_code"] = new OpenAiPropertyDefinition { Type = "string", Description = "Para birimi (varsayılan: TRY)" },
                        ["items"] = new OpenAiPropertyDefinition
                        {
                            Type = "array",
                            Description = "Sipariş kalemleri listesi",
                            Items = new OpenAiPropertyDefinition
                            {
                                Type = "object",
                                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                                {
                                    ["product_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ürün ID'si (GUID formatında)" },
                                    ["quantity"] = new OpenAiPropertyDefinition { Type = "integer", Description = "Adet (varsayılan: 1)" },
                                    ["unit_price"] = new OpenAiPropertyDefinition { Type = "number", Description = "Birim fiyat" },
                                    ["discount_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "İndirim oranı % (varsayılan: 0)" },
                                    ["tax_rate"] = new OpenAiPropertyDefinition { Type = "number", Description = "KDV oranı % (varsayılan: 0)" }
                                },
                                Required = ["product_id", "unit_price"]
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
                Description = "Ticimax'te daha önce oluşturulmuş bir siparişin tüm detaylarını getirir. Sipariş durumu, ürün listesi, ödeme bilgileri, kargo takip numarası/linki, teslimat ve fatura adresleri, fatura bilgileri, kampanyalar, hediye paketi/çeki bilgileri, tutarlar (toplam, KDV, indirim, kargo, maliyet), müşteri bilgileri (ad-soyad, e-posta), sipariş kaynağı ve pazaryeri detaylarını döner. Ticimax sipariş ID'si veya sipariş numarasından biriyle sorgulama yapılır.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["ticimax_order_id"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ticimax sipariş ID'si (sayısal)" },
                        ["ticimax_order_no"] = new OpenAiPropertyDefinition { Type = "string", Description = "Ticimax sipariş numarası (yazı formatında, örn: S-2024-00123)" }
                    },
                    Required = []
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = AddConversationNote,
                Description = "Müşteriden alınan önemli bilgileri konuşma notlarına kaydeder.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["note_type"] = new OpenAiPropertyDefinition { Type = "string", Description = "Not tipi: CUSTOMER_NAME, ADDRESS, CONTACT, PAYMENT, ORDER_CONFIRMED", Enum = ["CUSTOMER_NAME", "ADDRESS", "CONTACT", "PAYMENT", "ORDER_CONFIRMED"] },
                        ["note_text"] = new OpenAiPropertyDefinition { Type = "string", Description = "Kaydedilecek bilgi" }
                    },
                    Required = ["note_type", "note_text"]
                }
            },
            new OpenAiTool
            {
                Type = "function",
                Name = EscalateToHuman,
                Description = "Müşteri bir satış temsilcisiyle görüşmek istediğinde veya AI'ın çözemeyeceği bir durum olduğunda konuşmayı insana devreder. Müşteriye konuşmanın aktarıldığı bilgisi verilir.",
                Parameters = new OpenAiFunctionParameters
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["reason"] = new OpenAiPropertyDefinition { Type = "string", Description = "Devir sebebi (opsiyonel). Neden insana devredildiğini açıklar." }
                    },
                    Required = []
                }
            }
        ];
    }
}
