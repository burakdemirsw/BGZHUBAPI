using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// n11 tool tanımları ve yürütmesi. Kategori ağacının tamamı (n11_get_categories) modele sunulmaz; model n11_search_categories kullanır.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string N11CredentialHint = "Gerekli ayarlar: api_key (appKey), api_secret (appSecret), base_url (opsiyonel).";

    private static readonly HashSet<string> N11ToolNameSet = new(StringComparer.OrdinalIgnoreCase)
    {
        N11ToolNames.GetOrders,
        N11ToolNames.SaveInvoiceLink,
        N11ToolNames.SaveN11FaturamInvoiceLink,
        N11ToolNames.GetProducts,
        N11ToolNames.UpdatePriceAndStock,
        N11ToolNames.GetTaskDetail,
        N11ToolNames.SearchCategories,
        N11ToolNames.GetCustomerQuestions,
        N11ToolNames.GetCustomerQuestionDetail,
        N11ToolNames.AnswerCustomerQuestion,
        N11ToolNames.GetClaims,
        N11ToolNames.GetClaimDenyReasons,
        N11ToolNames.GetClaimPendingReasons,
        N11ToolNames.ApproveClaim,
        N11ToolNames.DenyClaim,
        N11ToolNames.PendClaim
    };

    private static bool IsN11Tool(string toolName) => N11ToolNameSet.Contains(toolName);

    private async Task<MarketplaceToolResult> ExecuteN11ToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = N11ToolNames.ProviderCode;

        switch (toolName.ToLowerInvariant())
        {
            case N11ToolNames.GetOrders:
            {
                var query = DeserializeOrDefault<N11OrderQuery>(payload) ?? new N11OrderQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetOrders,
                    () => _n11Service.GetOrdersAsync(companyId, query, cancellationToken), r => r.Content.Count);
            }
            case N11ToolNames.SaveInvoiceLink:
            {
                var request = DeserializeOrDefault<N11InvoiceLinkRequest>(payload) ?? new N11InvoiceLinkRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.SaveInvoiceLink,
                    () => _n11Service.SaveInvoiceLinkAsync(companyId, request, cancellationToken), _ => 1);
            }
            case N11ToolNames.SaveN11FaturamInvoiceLink:
            {
                var request = DeserializeOrDefault<N11FaturamInvoiceLinkRequest>(payload) ?? new N11FaturamInvoiceLinkRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.SaveN11FaturamInvoiceLink,
                    () => _n11Service.SaveN11FaturamInvoiceLinkAsync(companyId, request, cancellationToken), _ => 1);
            }
            case N11ToolNames.GetProducts:
            {
                var query = DeserializeOrDefault<N11ProductQuery>(payload) ?? new N11ProductQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetProducts,
                    () => _n11Service.GetProductsAsync(companyId, query, cancellationToken), r => r.Content.Count);
            }
            case N11ToolNames.UpdatePriceAndStock:
            {
                var request = DeserializeOrDefault<N11PriceStockUpdateRequest>(payload) ?? new N11PriceStockUpdateRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.UpdatePriceAndStock,
                    () => _n11Service.UpdatePriceAndStockAsync(companyId, request, cancellationToken), _ => request.Items?.Count);
            }
            case N11ToolNames.GetTaskDetail:
            {
                var query = DeserializeOrDefault<N11TaskDetailQuery>(payload) ?? new N11TaskDetailQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetTaskDetail,
                    () => _n11Service.GetTaskDetailAsync(companyId, query, cancellationToken), r => r.Skus?.Content.Count);
            }
            case N11ToolNames.SearchCategories:
            {
                var query = DeserializeOrDefault<N11CategorySearchQuery>(payload) ?? new N11CategorySearchQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.SearchCategories,
                    () => _n11Service.SearchCategoriesAsync(companyId, query, cancellationToken), r => r.Count);
            }
            case N11ToolNames.GetCustomerQuestions:
            {
                var query = DeserializeOrDefault<N11QuestionQuery>(payload) ?? new N11QuestionQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetCustomerQuestions,
                    () => _n11Service.GetCustomerQuestionsAsync(companyId, query, cancellationToken), r => r.Questions.Count);
            }
            case N11ToolNames.GetCustomerQuestionDetail:
            {
                var query = DeserializeOrDefault<N11QuestionDetailQuery>(payload) ?? new N11QuestionDetailQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetCustomerQuestionDetail,
                    () => _n11Service.GetCustomerQuestionDetailAsync(companyId, query, cancellationToken), _ => 1);
            }
            case N11ToolNames.AnswerCustomerQuestion:
            {
                var request = DeserializeOrDefault<N11AnswerQuestionRequest>(payload) ?? new N11AnswerQuestionRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.AnswerCustomerQuestion,
                    () => _n11Service.AnswerCustomerQuestionAsync(companyId, request, cancellationToken), _ => 1);
            }
            case N11ToolNames.GetClaims:
            {
                var query = DeserializeOrDefault<N11ClaimQuery>(payload) ?? new N11ClaimQuery();
                return await ExecuteTypedAsync(provider, N11ToolNames.GetClaims,
                    () => _n11Service.GetClaimsAsync(companyId, query, cancellationToken), r => r.Claims.Count);
            }
            case N11ToolNames.GetClaimDenyReasons:
                return await ExecuteTypedAsync(provider, N11ToolNames.GetClaimDenyReasons,
                    () => _n11Service.GetClaimDenyReasonsAsync(companyId, cancellationToken), r => r.Count);
            case N11ToolNames.GetClaimPendingReasons:
                return await ExecuteTypedAsync(provider, N11ToolNames.GetClaimPendingReasons,
                    () => _n11Service.GetClaimPendingReasonsAsync(companyId, cancellationToken), r => r.Count);
            case N11ToolNames.ApproveClaim:
            {
                var request = DeserializeOrDefault<N11ApproveClaimRequest>(payload) ?? new N11ApproveClaimRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.ApproveClaim,
                    () => _n11Service.ApproveClaimAsync(companyId, request, cancellationToken), _ => 1);
            }
            case N11ToolNames.DenyClaim:
            {
                var request = DeserializeOrDefault<N11DenyClaimRequest>(payload) ?? new N11DenyClaimRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.DenyClaim,
                    () => _n11Service.DenyClaimAsync(companyId, request, cancellationToken), _ => 1);
            }
            case N11ToolNames.PendClaim:
            {
                var request = DeserializeOrDefault<N11PendClaimRequest>(payload) ?? new N11PendClaimRequest();
                return await ExecuteTypedAsync(provider, N11ToolNames.PendClaim,
                    () => _n11Service.PendClaimAsync(companyId, request, cancellationToken), _ => 1);
            }
            default:
                return MarketplaceToolResult.Fail(provider, toolName, "n11 tool bulunamadı.");
        }
    }

    private static IReadOnlyList<OpenAiTool> BuildN11Tools() =>
    [
        N11Tool(N11ToolNames.GetOrders,
            "n11 sipariş paketlerini listeler (select): müşteri, adres, satırlar (fiyat, indirim, sellerInvoiceAmount), kargo ve durum geçmişi. "
            + "Tek istekte en fazla 15 günlük aralık döner; Kasım 2024 öncesi veri yoktur. Tarihler Türkiye saatidir.",
            new()
            {
                ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                ["packageId"] = new() { Type = "string", Description = "Paket numarası (opsiyonel)." },
                ["status"] = new() { Type = "string", Description = "Paket durumu (opsiyonel, tek değer).", Enum = ["Created", "Picking", "Shipped", "Cancelled", "Delivered", "Unpacked", "UnSupplied"] },
                ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                ["orderByDirection"] = new() { Type = "string", Description = "Sıralama yönü (opsiyonel).", Enum = ["ASC", "DESC"] },
                ["isSortByLastModifiedDate"] = new() { Type = "boolean", Description = "true: son güncellenmeye göre, false: oluşturulma tarihine göre sırala." },
                ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa. Varsayılan 0." },
                ["size"] = new() { Type = "integer", Description = "Sayfa boyutu (en fazla 100). Varsayılan 100." }
            }),

        N11Tool(N11ToolNames.GetProducts,
            "n11 satıcı ürünlerini listeler (select): başlık, stok kodu, grup kodu, kategori, satış/liste fiyatı, stok, KDV, komisyon, özellikler, görseller.",
            new()
            {
                ["id"] = new() { Type = "integer", Description = "n11 ürün kodu (opsiyonel)." },
                ["productMainId"] = new() { Type = "string", Description = "Ürün grup (model) kodu (opsiyonel)." },
                ["stockCode"] = new() { Type = "string", Description = "Satıcı stok kodu (opsiyonel, tek değer)." },
                ["saleStatus"] = new() { Type = "string", Description = "Satış durumu (opsiyonel).", Enum = ["On_Sale", "Out_Of_Stock"] },
                ["productStatus"] = new() { Type = "string", Description = "Ürün durumu (opsiyonel).", Enum = ["Active", "InCatalogApproval", "Suspended", "CatalogRejected", "Prohibited", "Unlisted", "InApproval"] },
                ["brandName"] = new() { Type = "string", Description = "Marka adı (opsiyonel)." },
                ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa. Varsayılan 0." },
                ["size"] = new() { Type = "integer", Description = "Sayfa boyutu (en fazla 250). Varsayılan 20." }
            }),

        N11Tool(N11ToolNames.UpdatePriceAndStock,
            "n11'de stok koduna göre fiyat ve/veya stok günceller; asenkron task açar ve task id döner (sonuç için n11_get_task_detail). "
            + "Bu bir yazma işlemidir: yalnızca kullanıcı kalemleri ve değerleri açıkça onayladıktan sonra çağır. "
            + "Fiyat güncellemesinde listPrice ve salePrice birlikte gönderilir, salePrice listPrice'tan büyük olamaz; gönderilmeyen alan değişmez.",
            new()
            {
                ["items"] = new()
                {
                    Type = "array",
                    Description = "Güncellenecek kalemler (en az 1, en fazla 1000).",
                    Items = new()
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenAiPropertyDefinition>
                        {
                            ["stockCode"] = new() { Type = "string", Description = "Satıcı stok kodu (zorunlu)." },
                            ["listPrice"] = new() { Type = "number", Description = "Liste fiyatı." },
                            ["salePrice"] = new() { Type = "number", Description = "Satış fiyatı." },
                            ["quantity"] = new() { Type = "integer", Description = "Stok adedi." },
                            ["currencyType"] = new() { Type = "string", Description = "Para birimi (opsiyonel).", Enum = ["TL", "USD", "EUR"] }
                        },
                        Required = ["stockCode"]
                    }
                }
            },
            ["items"]),

        N11Tool(N11ToolNames.GetTaskDetail,
            "n11 ürün task'ının (ör. n11_update_price_and_stock) sonucunu getirir: genel status (PROCESSED, IN_QUEUE, REJECT) ve stok kodu bazında SUCCESS/FAIL + nedenler.",
            new()
            {
                ["taskId"] = new() { Type = "integer", Description = "Task id (zorunlu)." }
            },
            ["taskId"]),

        N11Tool(N11ToolNames.SearchCategories,
            "n11 kategori ağacında ada göre arar; eşleşen kategorilerin id'sini ve tam yolunu döner. Ürün yalnızca en alt kırılım kategorilere yüklenir.",
            new()
            {
                ["name"] = new() { Type = "string", Description = "Kategori adında geçen metin (zorunlu)." },
                ["isLeafOnly"] = new() { Type = "boolean", Description = "true: yalnızca en alt kırılım. Varsayılan true." },
                ["maxResults"] = new() { Type = "integer", Description = "En fazla sonuç (1-200). Varsayılan 50." }
            },
            ["name"]),

        N11Tool(N11ToolNames.GetCustomerQuestions,
            "n11 mağazasına sorulan müşteri sorularını listeler (select). Tarih verilmezse son 7 gün; n11 bu listeyi dakikada bir kez verir. "
            + "Müşteri adı/e-postası için n11_get_customer_question_detail kullan.",
            new()
            {
                ["status"] = new() { Type = "string", Description = "OPEN: cevap bekleyen (varsayılan), CLOSED: cevaplanmış.", Enum = ["OPEN", "CLOSED"] },
                ["productId"] = new() { Type = "integer", Description = "n11 ürün kodu (opsiyonel)." },
                ["buyerEmail"] = new() { Type = "string", Description = "Müşteri e-postası (opsiyonel)." },
                ["subject"] = new() { Type = "string", Description = "Soru konusu (opsiyonel)." },
                ["startDate"] = new() { Type = "string", Format = "date", Description = "Başlangıç tarihi (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date", Description = "Bitiş tarihi (opsiyonel)." },
                ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa. Varsayılan 0." },
                ["size"] = new() { Type = "integer", Description = "Sayfa boyutu (en fazla 100). Varsayılan 20." }
            }),

        N11Tool(N11ToolNames.GetCustomerQuestionDetail,
            "n11 müşteri sorusunun detayını getirir: müşteri adı/e-postası, soru ve cevap tarihi, durum, ürün durumu.",
            new()
            {
                ["questionId"] = new() { Type = "integer", Description = "Soru id (n11_get_customer_questions çıktısındaki id, zorunlu)." }
            },
            ["questionId"]),

        N11Tool(N11ToolNames.AnswerCustomerQuestion,
            "n11'de cevap bekleyen (OPEN) bir müşteri sorusunu yanıtlar; her soru yalnızca bir kez yanıtlanır ve yanıt müşteriye yayınlanır. "
            + "Bu bir yazma işlemidir: yalnızca kullanıcı yanıt metnini açıkça onayladıktan sonra çağır.",
            new()
            {
                ["questionId"] = new() { Type = "integer", Description = "Yanıtlanacak soru id (zorunlu)." },
                ["answer"] = new() { Type = "string", Description = "Yanıt metni, 1-2048 karakter (zorunlu)." }
            },
            ["questionId", "answer"]),

        N11Tool(N11ToolNames.GetClaims,
            "n11 iade taleplerini listeler (select, sayfa başına 20): iade nedeni, ürün, adet, tutar, müşteri, kargo takip. Durum verilmezse REQUESTED (onay bekleyen).",
            new()
            {
                ["status"] = new() { Type = "string", Description = "İade durumu (opsiyonel).", Enum = ["REQUESTED", "CANCELLED", "DENIED", "PENDING", "PENDED", "APPROVED", "MANUAL_REFUND", "ALL"] },
                ["executer"] = new() { Type = "string", Description = "İşlemi yapan (opsiyonel).", Enum = ["BUYER", "SELLER", "OPERATOR", "SYSTEM", "SHIPMENT"] },
                ["searchInfoType"] = new() { Type = "string", Description = "Arama alanı; searchQuery ile birlikte (opsiyonel).", Enum = ["BUYEREMAIL", "RECIPIENTS", "BUYERNAME", "ORDERID", "PRODUCTID"] },
                ["searchQuery"] = new() { Type = "string", Description = "Aranan değer (opsiyonel)." },
                ["startDate"] = new() { Type = "string", Format = "date", Description = "Başlangıç tarihi (opsiyonel)." },
                ["endDate"] = new() { Type = "string", Format = "date", Description = "Bitiş tarihi (opsiyonel)." },
                ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa. Varsayılan 0." }
            }),

        N11Tool(N11ToolNames.GetClaimDenyReasons,
            "n11 iade ret nedenlerini (id + açıklama) getirir; n11_deny_claim için denyReasonId buradan seçilir.",
            []),

        N11Tool(N11ToolNames.GetClaimPendingReasons,
            "n11 iade erteleme nedenlerini (id + açıklama) getirir; n11_pend_claim için pendingReasonId buradan seçilir.",
            []),

        N11Tool(N11ToolNames.ApproveClaim,
            "n11 iade talebini onaylar. Bu bir yazma işlemidir: yalnızca kullanıcı onayladıktan sonra çağır.",
            new()
            {
                ["claimReturnId"] = new() { Type = "integer", Description = "İade talebi id (n11_get_claims çıktısındaki claimReturnId, zorunlu)." }
            },
            ["claimReturnId"]),

        N11Tool(N11ToolNames.DenyClaim,
            "n11 iade talebini reddeder. Bu bir yazma işlemidir: yalnızca kullanıcı ret nedenini ve açıklamayı onayladıktan sonra çağır.",
            new()
            {
                ["claimReturnId"] = new() { Type = "integer", Description = "İade talebi id (zorunlu)." },
                ["denyReasonId"] = new() { Type = "integer", Description = "Ret nedeni id (n11_get_claim_deny_reasons, zorunlu)." },
                ["denyReasonNote"] = new() { Type = "string", Description = "Ret açıklaması (zorunlu)." },
                ["deliveryReceiptNumber"] = new() { Type = "string", Description = "Teslim tutanağı no (opsiyonel)." },
                ["imageFirstUrl"] = new() { Type = "string", Description = "Kanıt görseli URL (opsiyonel)." }
            },
            ["claimReturnId", "denyReasonId", "denyReasonNote"]),

        N11Tool(N11ToolNames.PendClaim,
            "n11 iade talebini inceleme için erteler. Bu bir yazma işlemidir: yalnızca kullanıcı onayladıktan sonra çağır.",
            new()
            {
                ["claimReturnId"] = new() { Type = "integer", Description = "İade talebi id (zorunlu)." },
                ["pendingReasonId"] = new() { Type = "integer", Description = "Erteleme nedeni id (n11_get_claim_pending_reasons, zorunlu)." },
                ["pendingDayCount"] = new() { Type = "integer", Description = "Ertelenecek gün sayısı (zorunlu)." },
                ["pendingReasonNote"] = new() { Type = "string", Description = "Açıklama (zorunlu)." }
            },
            ["claimReturnId", "pendingReasonId", "pendingDayCount", "pendingReasonNote"]),

        N11Tool(N11ToolNames.SaveInvoiceLink,
            "n11 siparişine fatura linki kaydeder (https; pdf, png veya jpeg); siparişteki önceki link yenisiyle değişir. "
            + "e-ihracat siparişinde invoiceNumber ve invoiceDate zorunludur. Bu bir yazma işlemidir: yalnızca kullanıcı onayladıktan sonra çağır.",
            new()
            {
                ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                ["url"] = new() { Type = "string", Description = "Fatura linki (zorunlu)." },
                ["invoiceNumber"] = new() { Type = "string", Description = "Fatura numarası, 3 alfanümerik + 13 rakam (e-ihracatta zorunlu)." },
                ["invoiceDate"] = new() { Type = "string", Format = "date-time", Description = "Fatura tarihi (e-ihracatta zorunlu)." }
            },
            ["orderNumber", "url"]),

        N11Tool(N11ToolNames.SaveN11FaturamInvoiceLink,
            "n11faturam'da kesilmiş faturanın görüntüleme linkini (VKN/TCKN + fatura UUID + belge tipi) üretip n11 siparişine kaydeder. "
            + "Bu bir yazma işlemidir: yalnızca kullanıcı onayladıktan sonra çağır.",
            new()
            {
                ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                ["taxNumber"] = new() { Type = "string", Description = "Satıcının VKN (10 hane) veya TCKN'si (11 hane) (zorunlu)." },
                ["invoiceUuid"] = new() { Type = "string", Description = "n11faturam fatura UUID'si (zorunlu)." },
                ["isEInvoice"] = new() { Type = "boolean", Description = "true: e-fatura, false: e-arşiv. Varsayılan false." },
                ["invoiceNumber"] = new() { Type = "string", Description = "Fatura numarası (e-ihracatta zorunlu)." },
                ["invoiceDate"] = new() { Type = "string", Format = "date-time", Description = "Fatura tarihi (e-ihracatta zorunlu)." }
            },
            ["orderNumber", "taxNumber", "invoiceUuid"])
    ];

    private static OpenAiTool N11Tool(
        string name,
        string description,
        Dictionary<string, OpenAiPropertyDefinition> properties,
        List<string>? required = null)
        => new()
        {
            Type = "function",
            Name = name,
            Description = $"{description} {N11CredentialHint}",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = properties,
                Required = required ?? []
            }
        };
}
