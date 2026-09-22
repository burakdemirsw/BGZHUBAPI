using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// İdefix AI tool tanımları ve tool çağrısının servis metoduna yönlendirilmesi.
/// Router yalnızca bu sınıfa delege eder; İdefix tool'ları tek yerde tutulur.
/// </summary>
internal static class IdefixToolCatalog
{
    private const string CredentialHint = "Gerekli ayarlar: vendor_id, api_key, api_secret, pim_base_url / oms_base_url (opsiyonel).";

    /// <summary>
    /// Modele sunulacak İdefix tool listesini döner.
    /// </summary>
    public static IReadOnlyList<OpenAiTool> GetTools() =>
    [
        BuildOrdersTool(),
        BuildClaimsTool(),
        BuildProductsTool(),
        BuildUploadInventoryTool(),
        BuildInventoryResultTool(),
        BuildSendInvoiceLinkTool(),
        BuildCustomerQuestionsTool(),
        BuildQuestionByIdTool(IdefixToolNames.GetCustomerQuestion, "İdefix'te tek bir ürün sorusunu id ile getirir (soru metni, ürün, müşteri, verilmiş cevaplar)."),
        BuildAnswerCustomerQuestionTool(),
        BuildOrderQuestionsTool(),
        BuildQuestionByIdTool(IdefixToolNames.GetOrderQuestion, "İdefix'te tek bir sipariş sorusunu id ile getirir (sipariş no, sevkiyat, soru nedeni, son mesaj, okunma durumu)."),
        BuildAnswerOrderQuestionTool()
    ];

    /// <summary>
    /// Tool argümanlarını ilgili İdefix isteğine çevirip servis metodunu çalıştırır.
    /// </summary>
    public static Task<MarketplaceToolResult> ExecuteAsync(
        IIdefixService service,
        Guid companyId,
        string toolName,
        string payload,
        JsonSerializerOptions jsonOptions,
        CancellationToken cancellationToken)
    {
        T Read<T>(T fallback) => Deserialize<T>(payload, jsonOptions) ?? fallback;

        return toolName.ToLowerInvariant() switch
        {
            IdefixToolNames.GetProducts => service.GetProductsAsync(companyId, Read(new IdefixProductQuery()), cancellationToken),
            IdefixToolNames.UploadInventory => service.UploadInventoryAsync(companyId, Read(new IdefixInventoryUploadRequest()), cancellationToken),
            IdefixToolNames.GetInventoryResult => service.GetInventoryResultAsync(companyId, Read(new IdefixInventoryResultQuery()), cancellationToken),
            IdefixToolNames.GetOrders => service.GetOrdersAsync(companyId, Read(new IdefixOrderQuery()), cancellationToken),
            IdefixToolNames.SendInvoiceLink => service.SendInvoiceLinkAsync(companyId, Read(new IdefixInvoiceLinkRequest()), cancellationToken),
            IdefixToolNames.GetClaims => service.GetClaimsAsync(companyId, Read(new IdefixClaimQuery()), cancellationToken),
            IdefixToolNames.GetCustomerQuestions => service.GetCustomerQuestionsAsync(companyId, Read(new IdefixQuestionQuery()), cancellationToken),
            IdefixToolNames.GetCustomerQuestion => service.GetCustomerQuestionAsync(companyId, Read(new IdefixQuestionIdQuery()), cancellationToken),
            IdefixToolNames.AnswerCustomerQuestion => service.AnswerCustomerQuestionAsync(companyId, Read(new IdefixAnswerQuestionRequest()), cancellationToken),
            IdefixToolNames.GetOrderQuestions => service.GetOrderQuestionsAsync(companyId, Read(new IdefixOrderQuestionQuery()), cancellationToken),
            IdefixToolNames.GetOrderQuestion => service.GetOrderQuestionAsync(companyId, Read(new IdefixQuestionIdQuery()), cancellationToken),
            IdefixToolNames.AnswerOrderQuestion => service.AnswerOrderQuestionAsync(companyId, Read(new IdefixAnswerOrderQuestionRequest()), cancellationToken),
            _ => Task.FromResult(MarketplaceToolResult.Fail(IdefixToolNames.ProviderCode, toolName, $"Bilinmeyen İdefix tool'u: {toolName}"))
        };
    }

    private static T? Deserialize<T>(string json, JsonSerializerOptions jsonOptions)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, jsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş, iade & fatura
    // ══════════════════════════════════════════════════════════════

    private static OpenAiTool BuildOrdersTool()
        => Tool(IdefixToolNames.GetOrders,
            "İdefix sevkiyatlarını (satıcı bazlı siparişleri) çeker: ana sipariş no (orderNumber), sevkiyat id, müşteri, teslimat/fatura adresi, tutar ve indirimler, kargo firması ve takip no, durum geçmişi, ürün satırları (ad, barkod, fiyat, komisyon, hak ediş). "
            + "Durumlar: created, shipment_ready, shipment_picking, shipment_invoiced, shipment_cancelled, shipment_unsupplied, shipment_split, shipment_in_cargo, shipment_delivered, shipment_undeliver, shipment_approved. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["ids"] = new() { Type = "string", Description = "Sevkiyat numaraları, virgülle ayrılmış (opsiyonel)." },
                ["orderNumber"] = new() { Type = "string", Description = "İdefix ana sipariş numarası, örn. IDE642eabe9bd3b2 (opsiyonel)." },
                ["state"] = new() { Type = "string", Description = "Sevkiyat durumu (opsiyonel), örn. shipment_ready." },
                ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonraki sevkiyatlar (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar olan sevkiyatlar (opsiyonel)." },
                ["lastUpdatedAt"] = new() { Type = "string", Format = "date-time", Description = "Durumu bu tarihten sonra güncellenenler (opsiyonel)." },
                ["sortByField"] = new() { Type = "string", Enum = ["id", "createAt", "updateAt"], Description = "Sıralama alanı (opsiyonel, varsayılan id)." },
                ["sortDirection"] = new() { Type = "string", Enum = ["desc", "asc"], Description = "Sıralama yönü (opsiyonel, varsayılan desc)." },
                ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
            });

    private static OpenAiTool BuildClaimsTool()
        => Tool(IdefixToolNames.GetClaims,
            "İdefix iade taleplerini çeker: iade id, sipariş no, müşteri, iade kargo bilgisi, satırlar (ürün, barkod, tutar, müşteri/satıcı iade nedeni, durum, otomatik onay tarihi). "
            + "Durumlar: ready, in_cargo, waiting_vendor_approve, approved, decline, vendor_decline_request. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["ids"] = new() { Type = "string", Description = "İade (claim) id'leri, virgülle ayrılmış (opsiyonel)." },
                ["orderNumber"] = new() { Type = "string", Description = "İdefix ana sipariş numarası (opsiyonel)." },
                ["claimReason"] = new() { Type = "integer", Description = "İade sebep id'si (opsiyonel)." },
                ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonraki iadeler (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar olan iadeler (opsiyonel)." },
                ["lastUpdatedAt"] = new() { Type = "string", Format = "date-time", Description = "Durumu bu tarihten sonra güncellenenler (opsiyonel)." },
                ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
            });

    private static OpenAiTool BuildSendInvoiceLinkTool()
        => Tool(IdefixToolNames.SendInvoiceLink,
            "Satıcının kestiği e-Arşiv / e-Fatura linkini İdefix sevkiyatına iletir. Bu bir yazma işlemidir ve fatura müşteriye görünür: yalnızca kullanıcı sevkiyatı ve linki açıkça onayladıktan sonra çağır. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["shipmentId"] = new() { Type = "integer", Description = "Sevkiyat id'si (idefix_get_orders çıktısındaki id; orderNumber değil)." },
                ["invoiceLink"] = new() { Type = "string", Description = "Fatura linki (http/https)." }
            },
            ["shipmentId", "invoiceLink"]);

    // ══════════════════════════════════════════════════════════════
    // Ürün, stok & fiyat
    // ══════════════════════════════════════════════════════════════

    private static OpenAiTool BuildProductsTool()
        => Tool(IdefixToolNames.GetProducts,
            "İdefix ürün havuzuna gönderilen ürünleri listeler: barkod, başlık, ürün ana kodu (productMainId), stok kodu, stok, fiyat, tavsiye fiyat, kargoya veriliş süresi, görseller, eşleşme durumu (status) ve hata nedenleri. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["barcode"] = new() { Type = "string", Description = "Barkod filtresi (opsiyonel)." },
                ["state"] = new() { Type = "string", Description = "Ürün durumu filtresi (opsiyonel), örn. not_matched." },
                ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
            });

    private static OpenAiTool BuildUploadInventoryTool()
        => Tool(IdefixToolNames.UploadInventory,
            "İdefix'te onaylı ürünlerin stok ve/veya fiyatını barkod bazlı günceller. Bu bir yazma işlemidir ve ürünün satıştaki stok/fiyatını değiştirir: yalnızca kullanıcı ürünleri ve yeni değerleri açıkça onayladıktan sonra çağır. "
            + "Yalnızca değişecek alanları gönder. İşlem asenkron çalışır ve batchRequestId döner; sonucu idefix_get_inventory_result ile sorgula. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["items"] = new()
                {
                    Type = "array",
                    Description = "Güncellenecek kalemler (en az 1).",
                    Items = new()
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenAiPropertyDefinition>
                        {
                            ["barcode"] = new() { Type = "string", Description = "Ürün barkodu (zorunlu)." },
                            ["price"] = new() { Type = "number", Description = "İdefix satış fiyatı." },
                            ["comparePrice"] = new() { Type = "number", Description = "Tavsiye edilen satış fiyatı; fiyat verilip bu boş bırakılırsa 0 gönderilir." },
                            ["inventoryQuantity"] = new() { Type = "integer", Description = "Satılabilir stok adedi." },
                            ["maximumPurchasableQuantity"] = new() { Type = "integer", Description = "Tek siparişte alınabilecek en fazla adet." },
                            ["deliveryDuration"] = new() { Type = "integer", Description = "Kargoya verilme süresi (gün)." },
                            ["deliveryType"] = new() { Type = "string", Enum = ["regular", "same_day_shipping"], Description = "Kargolanma tipi." }
                        },
                        Required = ["barcode"]
                    }
                }
            },
            ["items"]);

    private static OpenAiTool BuildInventoryResultTool()
        => Tool(IdefixToolNames.GetInventoryResult,
            "İdefix stok ve fiyat gönderiminin sonucunu batchRequestId ile sorgular: işlem durumu ve kalem bazlı durum (created, completed, decline) ile hata nedeni (PRODUCT_NOT_FOUND, CATALOG_PRICE_LOCKED ...). " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["batchRequestId"] = new() { Type = "string", Description = "idefix_update_price_and_inventory yanıtındaki batchRequestId." }
            },
            ["batchRequestId"]);

    // ══════════════════════════════════════════════════════════════
    // Ürün & sipariş soruları
    // ══════════════════════════════════════════════════════════════

    private static OpenAiTool BuildCustomerQuestionsTool()
        => Tool(IdefixToolNames.GetCustomerQuestions,
            "İdefix'te müşterilerin ürünler hakkında sorduğu soruları listeler (soru id, ürün, soru metni, verilmiş cevaplar, tarih, müşteri). Cevaplanmamış sorular productQuestionAnswer listesi boş olanlardır. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["barcode"] = new() { Type = "string", Description = "Ürün barkodu (opsiyonel)." },
                ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonraki sorular (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar olan sorular (opsiyonel)." },
                ["sort"] = new() { Type = "string", Enum = ["newest", "oldest"], Description = "Sıralama (opsiyonel, varsayılan newest)." },
                ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu (en fazla 50). Varsayılan 50." }
            });

    private static OpenAiTool BuildAnswerCustomerQuestionTool()
        => Tool(IdefixToolNames.AnswerCustomerQuestion,
            "İdefix'te bir ürün sorusunu yanıtlar. Bu bir yazma işlemidir ve yanıt müşteriye yayınlanır: yalnızca kullanıcı yanıt metnini açıkça onayladıktan sonra çağır. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["questionId"] = new() { Type = "integer", Description = "Yanıtlanacak sorunun id değeri (idefix_get_customer_questions çıktısındaki id)." },
                ["answer"] = new() { Type = "string", Description = "Müşteriye yayınlanacak yanıt metni." }
            },
            ["questionId", "answer"]);

    private static OpenAiTool BuildOrderQuestionsTool()
        => Tool(IdefixToolNames.GetOrderQuestions,
            "İdefix'te müşterilerin siparişleri hakkında sorduğu soruları listeler (soru id, sipariş no, sevkiyat id, soru nedeni, ürün kodu, son mesaj ve tarihi, okunma durumu). " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["orderNumber"] = new() { Type = "string", Description = "İdefix ana sipariş numarası (opsiyonel)." },
                ["shipmentId"] = new() { Type = "integer", Description = "Sevkiyat id'si (opsiyonel)." },
                ["status"] = new() { Type = "string", Enum = ["answered", "unanswered"], Description = "Cevap durumu (opsiyonel)." },
                ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonraki sorular (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar olan sorular (opsiyonel)." },
                ["sort"] = new() { Type = "string", Enum = ["newest", "oldest"], Description = "Sıralama (opsiyonel, varsayılan newest)." },
                ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
            });

    private static OpenAiTool BuildAnswerOrderQuestionTool()
        => Tool(IdefixToolNames.AnswerOrderQuestion,
            "İdefix'te bir sipariş sorusunu yanıtlar. Bu bir yazma işlemidir ve yanıt müşteriye iletilir: yalnızca kullanıcı yanıt metnini açıkça onayladıktan sonra çağır. " + CredentialHint,
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["questionId"] = new() { Type = "integer", Description = "Yanıtlanacak sipariş sorusunun id değeri (idefix_get_order_questions çıktısındaki id)." },
                ["answer"] = new() { Type = "string", Description = "Müşteriye iletilecek yanıt metni." }
            },
            ["questionId", "answer"]);

    private static OpenAiTool BuildQuestionByIdTool(string toolName, string description)
        => Tool(toolName, $"{description} {CredentialHint}",
            new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["questionId"] = new() { Type = "integer", Description = "Sorunun id değeri." }
            },
            ["questionId"]);

    private static OpenAiTool Tool(string name, string description, Dictionary<string, OpenAiPropertyDefinition> properties, List<string>? required = null)
        => new()
        {
            Type = "function",
            Name = name,
            Description = description,
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = properties,
                Required = required
            }
        };
}
