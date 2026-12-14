using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.InvoiceIntegrator;
using Extension.Application.DTOs.Marketplace;
using Ai.Application.Services;
using Extension.Application.Services.InvoiceIntegrator;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.InvoiceIntegrator;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Nebim dışı pazaryeri function tool yönlendiricisi.
/// </summary>
public partial class MarketplaceToolRouter : IMarketplaceToolRouter
{
    private const string TrendyolGetOrdersTool = "trendyol_get_orders";
    private const string TrendyolGetOrdersByDateTool = "trendyol_get_orders_by_date";
    private const int TrendyolOrderMaxPageSize = 200;
    private const string TrendyolGetOrderByOrderNumberTool = "trendyol_get_order_by_order_number";
    private const string TrendyolGetOrderByPackageNumberTool = "trendyol_get_order_by_package_number";
    private const string TrendyolGetProductsInventoryTool = "trendyol_get_products_inventory";
    private const string TrendyolUpdatePriceAndInventoryTool = "trendyol_update_price_and_inventory";
    private const string TrendyolGetBatchRequestResultTool = "trendyol_get_batch_request_result";
    private const string TrendyolGetProductByBarcodeTool = "trendyol_get_product_by_barcode";
    private const string TrendyolGetCustomerQuestionsTool = "trendyol_get_customer_questions";
    private const string TrendyolAnswerCustomerQuestionTool = "trendyol_answer_customer_question";
    private const string TrendyolGetClaimsTool = "trendyol_get_claims";
    private const string TrendyolApproveClaimItemsTool = "trendyol_approve_claim_items";
    private const string BeymenGetOrdersTool = "beymen_get_orders";
    private const string BeymenGetCustomerQuestionsTool = "beymen_get_customer_questions";
    private const string BeymenAnswerCustomerQuestionTool = "beymen_answer_customer_question";
    private const string BeymenReportQuestionIssueTool = "beymen_report_question_issue";
    private const string CicekSepetiGetOrdersTool = "ciceksepeti_get_orders";
    private const string CicekSepetiGetProductsTool = "ciceksepeti_get_products";
    private const string CicekSepetiUpdatePriceAndStockTool = "ciceksepeti_update_price_and_stock";
    private const string CicekSepetiGetBatchStatusTool = "ciceksepeti_get_batch_status";
    private const string CicekSepetiGetClaimsTool = "ciceksepeti_get_claims";
    private const string CicekSepetiMarkRefundReceivedTool = "ciceksepeti_mark_refund_received";
    private const string CicekSepetiGetCustomerQuestionsTool = "ciceksepeti_get_customer_questions";
    private const string CicekSepetiAnswerCustomerQuestionTool = "ciceksepeti_answer_customer_question";
    private const string CicekSepetiGetQuestionActionsTool = "ciceksepeti_get_question_actions";
    private const string BoynerGetOrdersTool = "boyner_get_orders";
    private const string BoynerGetProductsTool = "boyner_get_products";
    private const string BoynerGetProductStockTool = "boyner_get_product_stock";
    private const string BoynerGetBatchRequestResultTool = "boyner_get_batch_request_result";
    private const string TicimaxGetOrderByOrderIdTool = "ticimax_get_order_by_order_id";
    private const string TicimaxGetOrderByOrderNumberTool = "ticimax_get_order_by_order_number";
    private const string TicimaxGetProductsTool = "ticimax_get_products";
    private const string TicimaxGetStocksTool = "ticimax_get_stocks";
    private const string IdeasoftGetOrdersTool = "ideasoft_get_orders";
    private const string ShopifyGetOrdersTool = "shopify_get_orders";
    private const string IkasGetOrdersTool = "ikas_get_orders";
    private const string IkasGetProductsTool = "ikas_get_products";
    private const string IkasGetStocksTool = "ikas_get_stocks";
    private const string HepsiburadaGetOrdersTool = "hepsiburada_get_orders";
    private const string HepsiburadaGetCustomerQuestionsTool = "hepsiburada_get_customer_questions";
    private const string HepsiburadaAnswerCustomerQuestionTool = "hepsiburada_answer_customer_question";
    private const string HepsiburadaGetCustomerQuestionCountsTool = "hepsiburada_get_customer_question_counts";
    private const string ModanisaGetOrdersTool = "modanisa_get_orders";
    private const string ModanisaGetProductsTool = "modanisa_get_products";
    private const string ModanisaUpdatePriceTool = "modanisa_update_price";
    private const string ModanisaUpdateStockTool = "modanisa_update_stock";
    private const string DhlGetPackageStatusTool = "dhl_get_package_status";
    private const string HepsijetGetTrackingTool = "hepsijet_get_tracking";
    private const string YurticiGetTrackingTool = "yurtici_get_tracking";
    private const string ArasGetTrackingTool = "aras_get_tracking";
    private const string SuratGetTrackingTool = "surat_get_tracking";
    private const string TrendyolEFaturamGetTaxPayersTool = "trendyolefaturam_get_taxpayers";
    private const string TrendyolEFaturamGetEArchiveStatusTool = "trendyolefaturam_get_earchive_status";
    private const string TrendyolEFaturamGetEInvoiceStatusTool = "trendyolefaturam_get_einvoice_status";
    private const string TrendyolEFaturamGetSentReplyTool = "trendyolefaturam_get_sent_reply";
    private const string TrendyolEFaturamCancelEArchiveTool = "trendyolefaturam_cancel_earchive";
    private const string TrendyolEFaturamReSendEInvoiceTool = "trendyolefaturam_resend_einvoice";

    // Modeller sayısal argümanları bazen string olarak gönderir ("quantity":"10"); bu durumda argümanlar düşmesin.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly Dictionary<string, string> ProviderCodeAliases = new(StringComparer.Ordinal)
    {
        ["ikas"] = "ikas",
        ["trendyol"] = "trendyol",
        ["ticimax"] = "ticimax",
        ["beymen"] = "beymen",
        ["boyner"] = "boyner",
        ["n11"] = N11ToolNames.ProviderCode,
        ["ideasoft"] = "ideasoft",
        ["shopify"] = "shopify",
        ["hepsiburada"] = "hepsiburada",
        ["ciceksepeti"] = CicekSepetiService.ProviderCode,
        ["modanisa"] = "modanisa",
        ["idefix"] = IdefixToolNames.ProviderCode,
        ["dhl"] = "dhlcargo",
        ["dhlkargo"] = "dhlcargo",
        ["dhlcargo"] = "dhlcargo",
        ["hepsijet"] = "hepsijetcargo",
        ["hepsijetkargo"] = "hepsijetcargo",
        ["hepsijetcargo"] = "hepsijetcargo",
        ["yurtici"] = "yurticicargo",
        ["yurticikargo"] = "yurticicargo",
        ["yurticicargo"] = "yurticicargo",
        ["aras"] = "arascargo",
        ["araskargo"] = "arascargo",
        ["arascargo"] = "arascargo",
        ["surat"] = "suratcargo",
        ["suratkargo"] = "suratcargo",
        ["suratcargo"] = "suratcargo",
        ["trendyolefaturam"] = TrendyolEFaturamService.ProviderCode,
        ["trendyolefatura"] = TrendyolEFaturamService.ProviderCode,
        ["efaturam"] = TrendyolEFaturamService.ProviderCode
    };

    private readonly ITrendyolService _trendyolService;
    private readonly IBeymenService _beymenService;
    private readonly IBoynerService _boynerService;
    private readonly IN11Service _n11Service;
    private readonly ITicimaxService _ticimaxService;
    private readonly IIdeasoftService _ideasoftService;
    private readonly IIkasService _ikasService;
    private readonly IShopifyService _shopifyService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly ICicekSepetiService _cicekSepetiService;
    private readonly IModanisaService _modanisaService;
    private readonly IIdefixService _idefixService;
    private readonly IDhlCargoService _dhlCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly IArasCargoService _arasCargoService;
    private readonly ISuratCargoService _suratCargoService;
    private readonly ITrendyolEFaturamService _trendyolEFaturamService;
    private readonly IExtensionRequestLogContextAccessor _extensionRequestLogContextAccessor;

    /// <summary>
    /// Sağlayıcıya özel dosyalarda (MarketplaceToolRouter.{Sağlayıcı}.cs) tanımlanan ek tool setleri; bu dosyadaki
    /// tanımlara eklenir. Yeni sağlayıcı tool'u bu dosyaya değil, sağlayıcının kendi dosyasına yazılır.
    /// </summary>
    private readonly ProviderToolSet[] _extraToolSets;

    public MarketplaceToolRouter(
        ITrendyolService trendyolService,
        IBeymenService beymenService,
        IBoynerService boynerService,
        IN11Service n11Service,
        ITicimaxService ticimaxService,
        IIdeasoftService ideasoftService,
        IIkasService ikasService,
        IShopifyService shopifyService,
        IHepsiburadaService hepsiburadaService,
        ICicekSepetiService cicekSepetiService,
        IModanisaService modanisaService,
        IIdefixService idefixService,
        IDhlCargoService dhlCargoService,
        IHepsijetCargoService hepsijetCargoService,
        IYurticiCargoService yurticiCargoService,
        IArasCargoService arasCargoService,
        ISuratCargoService suratCargoService,
        ITrendyolEFaturamService trendyolEFaturamService,
        IExtensionRequestLogContextAccessor extensionRequestLogContextAccessor)
    {
        _trendyolService = trendyolService;
        _beymenService = beymenService;
        _boynerService = boynerService;
        _n11Service = n11Service;
        _ticimaxService = ticimaxService;
        _ideasoftService = ideasoftService;
        _ikasService = ikasService;
        _shopifyService = shopifyService;
        _hepsiburadaService = hepsiburadaService;
        _cicekSepetiService = cicekSepetiService;
        _modanisaService = modanisaService;
        _idefixService = idefixService;
        _dhlCargoService = dhlCargoService;
        _hepsijetCargoService = hepsijetCargoService;
        _yurticiCargoService = yurticiCargoService;
        _arasCargoService = arasCargoService;
        _suratCargoService = suratCargoService;
        _trendyolEFaturamService = trendyolEFaturamService;
        _extensionRequestLogContextAccessor = extensionRequestLogContextAccessor;
        _extraToolSets =
        [
            CreateTicimaxToolSet(),
            CreateIkasToolSet(),
            CreateHepsiburadaToolSet(),
            CreateShopifyToolSet(),
            CreateTrendyolToolSet(),
            CreateBeymenToolSet(),
            CreateBoynerToolSet(),
            CreateIdeasoftToolSet(),
            CreateCicekSepetiToolSet()
        ];
    }

    public IReadOnlyList<OpenAiTool> GetTools(string providerCode)
    {
        var canonicalCode = ResolveCanonicalProviderCode(providerCode);
        if (canonicalCode is null)
            return [];

        IReadOnlyList<OpenAiTool> baseTools = canonicalCode switch
        {
            "ikas" =>
            [
                BuildIkasOrdersTool(),
                BuildIkasProductsTool(),
                BuildIkasStocksTool()
            ],
            "trendyol" =>
            [
                BuildTrendyolOrdersTool(),
                BuildTrendyolOrdersByDateTool(),
                BuildTrendyolOrderByOrderNumberTool(),
                BuildTrendyolOrderByPackageNumberTool(),
                BuildTrendyolProductsInventoryTool(),
                BuildTrendyolUpdatePriceAndInventoryTool(),
                BuildTrendyolBatchRequestResultTool(),
                BuildTrendyolProductByBarcodeTool(),
                BuildTrendyolCustomerQuestionsTool(),
                BuildTrendyolAnswerCustomerQuestionTool(),
                BuildTrendyolClaimsTool(),
                BuildTrendyolApproveClaimItemsTool()
            ],
            "ticimax" =>
            [
                BuildTicimaxOrderByOrderIdTool(),
                BuildTicimaxOrderByOrderNumberTool(),
                BuildTicimaxProductsTool(),
                BuildTicimaxStocksTool()
            ],
            "beymen" =>
            [
                BuildBeymenOrdersTool(),
                BuildBeymenCustomerQuestionsTool(),
                BuildBeymenAnswerCustomerQuestionTool(),
                BuildBeymenReportQuestionIssueTool()
            ],
            "boyner" =>
            [
                BuildBoynerOrdersTool(),
                BuildBoynerProductStockTool(),
                BuildBoynerProductsTool(),
                BuildBoynerBatchRequestResultTool()
            ],
            "ideasoft" => [BuildIdeasoftOrdersTool()],
            N11ToolNames.ProviderCode => BuildN11Tools(),
            "shopify" => [BuildShopifyOrdersTool()],
            "hepsiburada" =>
            [
                BuildHepsiburadaOrdersTool(),
                BuildHepsiburadaCustomerQuestionsTool(),
                BuildHepsiburadaAnswerCustomerQuestionTool(),
                BuildHepsiburadaCustomerQuestionCountsTool()
            ],
            CicekSepetiService.ProviderCode =>
            [
                BuildCicekSepetiOrdersTool(),
                BuildCicekSepetiProductsTool(),
                BuildCicekSepetiUpdatePriceAndStockTool(),
                BuildCicekSepetiBatchStatusTool(),
                BuildCicekSepetiClaimsTool(),
                BuildCicekSepetiMarkRefundReceivedTool(),
                BuildCicekSepetiCustomerQuestionsTool(),
                BuildCicekSepetiAnswerCustomerQuestionTool(),
                BuildCicekSepetiQuestionActionsTool()
            ],
            "modanisa" =>
            [
                BuildModanisaOrdersTool(),
                BuildModanisaProductsTool(),
                BuildModanisaUpdatePriceTool(),
                BuildModanisaUpdateStockTool()
            ],
            IdefixToolNames.ProviderCode => IdefixToolCatalog.GetTools(),
            "dhlcargo" => [BuildDhlPackageStatusTool()],
            "hepsijetcargo" => [BuildHepsijetTrackingTool()],
            "yurticicargo" => [BuildYurticiTrackingTool()],
            "arascargo" => [BuildArasTrackingTool()],
            "suratcargo" => [BuildSuratTrackingTool()],
            TrendyolEFaturamService.ProviderCode =>
            [
                BuildTrendyolEFaturamTaxPayersTool(),
                BuildTrendyolEFaturamEArchiveStatusTool(),
                BuildTrendyolEFaturamEInvoiceStatusTool(),
                BuildTrendyolEFaturamSentReplyTool(),
                BuildTrendyolEFaturamCancelEArchiveTool(),
                BuildTrendyolEFaturamReSendEInvoiceTool()
            ],
            _ => []
        };

        var extraTools = _extraToolSets
            .Where(set => set.ProviderCode == canonicalCode)
            .SelectMany(set => set.Tools)
            .ToList();
        return baseTools.Concat(extraTools).Select(WithResultView).ToList();
    }

    private ProviderToolSet? FindExtraToolSet(string toolName)
        => _extraToolSets.FirstOrDefault(set => set.Contains(toolName));

    /// <summary>
    /// Extension kodunu / mention takma adını router'ın tanıdığı kanonik provider koduna çevirir.
    /// </summary>
    private static string? ResolveCanonicalProviderCode(string providerCode)
    {
        var normalized = NormalizeProviderCode(providerCode);
        if (string.IsNullOrEmpty(normalized))
            return null;

        return ProviderCodeAliases.TryGetValue(normalized, out var canonicalCode)
            ? canonicalCode
            : null;
    }

    private static string NormalizeProviderCode(string providerCode)
    {
        if (string.IsNullOrWhiteSpace(providerCode))
            return string.Empty;

        var decomposed = providerCode.Trim().TrimStart('@').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    public bool CanHandle(string toolName)
    {
        return FindExtraToolSet(toolName) is not null
            || toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetProductsInventoryTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolUpdatePriceAndInventoryTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetProductByBarcodeTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetClaimsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolApproveClaimItemsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenReportQuestionIssueTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetProductStockTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetStocksTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetStocksTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetCustomerQuestionCountsTool, StringComparison.OrdinalIgnoreCase)
            || IsModanisaTool(toolName)
            || IdefixToolNames.Contains(toolName)
            || toolName.Equals(DhlGetPackageStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || IsCicekSepetiTool(toolName)
            || IsN11Tool(toolName)
            || IsTrendyolEFaturamTool(toolName);
    }

    private static bool IsCicekSepetiTool(string toolName)
        => toolName.Equals(CicekSepetiGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiUpdatePriceAndStockTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiGetBatchStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiGetClaimsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiMarkRefundReceivedTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(CicekSepetiGetQuestionActionsTool, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrendyolEFaturamTool(string toolName)
        => toolName.Equals(TrendyolEFaturamGetTaxPayersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolEFaturamGetEArchiveStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolEFaturamGetEInvoiceStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolEFaturamGetSentReplyTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolEFaturamCancelEArchiveTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolEFaturamReSendEInvoiceTool, StringComparison.OrdinalIgnoreCase);

    private static bool IsModanisaTool(string toolName)
        => toolName.Equals(ModanisaGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ModanisaGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ModanisaUpdatePriceTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ModanisaUpdateStockTool, StringComparison.OrdinalIgnoreCase);

    public async Task<MarketplaceToolResult> ExecuteToolAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            return MarketplaceToolResult.Fail("unknown", string.Empty, "Tool adı zorunludur.");

        var providerCode = FindExtraToolSet(toolName)?.ProviderCode ?? ResolveProviderCodeByToolName(toolName);
        _extensionRequestLogContextAccessor.Set(companyId, providerCode, toolName);
        try
        {
            var result = await ExecuteToolCoreAsync(companyId, toolName, argumentsJson, cancellationToken);
            return ApplyResultView(toolName, argumentsJson, result);
        }
        finally
        {
            _extensionRequestLogContextAccessor.Clear();
        }
    }

    private static string ResolveProviderCodeByToolName(string toolName)
    {
        if (toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetProductsInventoryTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolUpdatePriceAndInventoryTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetProductByBarcodeTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetClaimsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolApproveClaimItemsTool, StringComparison.OrdinalIgnoreCase))
            return "trendyol";

        if (toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenReportQuestionIssueTool, StringComparison.OrdinalIgnoreCase))
            return "beymen";

        if (toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetProductStockTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase))
            return "boyner";

        if (toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetStocksTool, StringComparison.OrdinalIgnoreCase))
            return "ticimax";

        if (toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "ideasoft";

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetProductsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetStocksTool, StringComparison.OrdinalIgnoreCase))
            return "ikas";

        if (toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "shopify";

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetCustomerQuestionCountsTool, StringComparison.OrdinalIgnoreCase))
            return "hepsiburada";

        if (IsModanisaTool(toolName))
            return "modanisa";

        if (IdefixToolNames.Contains(toolName))
            return IdefixToolNames.ProviderCode;

        if (toolName.Equals(DhlGetPackageStatusTool, StringComparison.OrdinalIgnoreCase))
            return "dhlcargo";

        if (toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "hepsijetcargo";

        if (toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "yurticicargo";

        if (toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "arascargo";

        if (toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "suratcargo";

        if (IsCicekSepetiTool(toolName))
            return CicekSepetiService.ProviderCode;

        if (IsN11Tool(toolName))
            return N11ToolNames.ProviderCode;

        if (IsTrendyolEFaturamTool(toolName))
            return TrendyolEFaturamService.ProviderCode;

        return "unknown";
    }

    private async Task<MarketplaceToolResult> ExecuteToolCoreAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        var payload = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        var extraToolSet = FindExtraToolSet(toolName);
        if (extraToolSet is not null)
            return await extraToolSet.ExecuteAsync(companyId, toolName, payload, cancellationToken);

        if (IsCicekSepetiTool(toolName))
            return await ExecuteCicekSepetiToolAsync(companyId, toolName, payload, cancellationToken);

        if (IsN11Tool(toolName))
            return await ExecuteN11ToolAsync(companyId, toolName, payload, cancellationToken);

        if (toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetOrdersTool,
                () => ListTrendyolOrdersAsync(companyId, query, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            if (!query.StartDate.HasValue || !query.EndDate.HasValue)
                return MarketplaceToolResult.Fail("trendyol", TrendyolGetOrdersByDateTool, "startDate ve endDate zorunludur.");

            return await ExecuteTypedAsync("trendyol", TrendyolGetOrdersByDateTool,
                () => ListTrendyolOrdersAsync(companyId, query, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetOrderByOrderNumberTool,
                () => _trendyolService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber ?? string.Empty, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetOrderByPackageNumberTool,
                () => _trendyolService.GetOrderByPackageNumberAsync(companyId, query.PackageNumber ?? string.Empty, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolGetProductsInventoryTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolProductInventoryQuery>(payload) ?? new TrendyolProductInventoryQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetProductsInventoryTool,
                () => _trendyolService.GetProductsInventoryAndPriceAsync(companyId, query, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolUpdatePriceAndInventoryTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TrendyolUpdatePriceAndInventoryRequest>(payload) ?? new TrendyolUpdatePriceAndInventoryRequest();
            return await ExecuteTypedAsync("trendyol", TrendyolUpdatePriceAndInventoryTool,
                () => _trendyolService.UpdatePriceAndInventoryAsync(companyId, request, cancellationToken), _ => request.Items?.Count);
        }

        if (toolName.Equals(TrendyolGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolBatchRequestQuery>(payload) ?? new TrendyolBatchRequestQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetBatchRequestResultTool,
                () => _trendyolService.GetBatchRequestResultAsync(companyId, query.BatchRequestId ?? string.Empty, cancellationToken), r => r?.Items.Count);
        }

        if (toolName.Equals(TrendyolGetProductByBarcodeTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolProductBaseQuery>(payload) ?? new TrendyolProductBaseQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetProductByBarcodeTool,
                () => _trendyolService.GetProductBaseByBarcodeAsync(companyId, query.Barcode ?? string.Empty, cancellationToken), r => r is null ? 0 : 1);
        }

        if (toolName.Equals(TrendyolGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolQuestionQuery>(payload) ?? new TrendyolQuestionQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetCustomerQuestionsTool,
                () => _trendyolService.GetCustomerQuestionsAsync(companyId, query, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TrendyolAnswerQuestionRequest>(payload) ?? new TrendyolAnswerQuestionRequest();
            return await ExecuteTypedAsync("trendyol", TrendyolAnswerCustomerQuestionTool,
                () => _trendyolService.AnswerCustomerQuestionAsync(companyId, request, cancellationToken), _ => 1);
        }

        if (toolName.Equals(TrendyolGetClaimsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolClaimQuery>(payload) ?? new TrendyolClaimQuery();
            return await ExecuteTypedAsync("trendyol", TrendyolGetClaimsTool,
                () => _trendyolService.GetClaimsAsync(companyId, query, cancellationToken), r => r?.Content.Count);
        }

        if (toolName.Equals(TrendyolApproveClaimItemsTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TrendyolApproveClaimItemsRequest>(payload) ?? new TrendyolApproveClaimItemsRequest();
            return await ExecuteTypedAsync("trendyol", TrendyolApproveClaimItemsTool,
                async () =>
                {
                    await _trendyolService.ApproveClaimItemsAsync(companyId, request, cancellationToken);
                    return new { success = true };
                },
                _ => request.ClaimLineItemIds?.Count);
        }

        if (toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BeymenOrderQuery>(payload) ?? new BeymenOrderQuery();
            return await _beymenService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(BeymenGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BeymenQuestionQuery>(payload) ?? new BeymenQuestionQuery();
            return await _beymenService.GetCustomerQuestionsAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(BeymenAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<BeymenAnswerQuestionRequest>(payload) ?? new BeymenAnswerQuestionRequest();
            return await _beymenService.AnswerCustomerQuestionAsync(companyId, request, cancellationToken);
        }

        if (toolName.Equals(BeymenReportQuestionIssueTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<BeymenReportQuestionIssueRequest>(payload) ?? new BeymenReportQuestionIssueRequest();
            return await _beymenService.ReportQuestionIssueAsync(companyId, request, cancellationToken);
        }

        if (IdefixToolNames.Contains(toolName))
            return await IdefixToolCatalog.ExecuteAsync(_idefixService, companyId, toolName, payload, JsonOptions, cancellationToken);

        if (toolName.Equals(ModanisaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ModanisaOrderQuery>(payload) ?? new ModanisaOrderQuery();
            return await _modanisaService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(ModanisaGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ModanisaProductQuery>(payload) ?? new ModanisaProductQuery();
            return await _modanisaService.GetProductsAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(ModanisaUpdatePriceTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ModanisaUpdatePriceRequest>(payload) ?? new ModanisaUpdatePriceRequest();
            return await _modanisaService.UpdatePriceAsync(companyId, request, cancellationToken);
        }

        if (toolName.Equals(ModanisaUpdateStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ModanisaUpdateStockRequest>(payload) ?? new ModanisaUpdateStockRequest();
            return await _modanisaService.UpdateStockAsync(companyId, request, cancellationToken);
        }

        if (toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BoynerOrderQuery>(payload) ?? new BoynerOrderQuery();
            var result = await _boynerService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "boyner",
                BoynerGetOrdersTool,
                JsonSerializer.Serialize(result),
                result?.Content.Count ?? 0);
        }

        if (toolName.Equals(BoynerGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<BoynerProductQuery>(payload) ?? new BoynerProductQuery();
                var result = await _boynerService.GetProductsAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("boyner", BoynerGetProductsTool, JsonSerializer.Serialize(result), result?.Content.Count ?? 0);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("boyner", BoynerGetProductsTool, ex.Message);
            }
        }

        if (toolName.Equals(BoynerGetProductStockTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<BoynerProductStockQuery>(payload) ?? new BoynerProductStockQuery();
                var result = await _boynerService.GetProductStockAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("boyner", BoynerGetProductStockTool, JsonSerializer.Serialize(result), result.Items.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("boyner", BoynerGetProductStockTool, ex.Message);
            }
        }

        if (toolName.Equals(BoynerGetBatchRequestResultTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<BoynerBatchRequestQuery>(payload) ?? new BoynerBatchRequestQuery();
                var result = await _boynerService.GetBatchRequestResultAsync(companyId, query.BatchRequestId ?? string.Empty, cancellationToken);
                return MarketplaceToolResult.Ok("boyner", BoynerGetBatchRequestResultTool, JsonSerializer.Serialize(result), result?.Items.Count ?? 0);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("boyner", BoynerGetBatchRequestResultTool, ex.Message);
            }
        }

        if (toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            if (query.OrderId is null or <= 0)
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetOrderByOrderIdTool, "orderId zorunludur.");

            var order = await _ticimaxService.GetOrderByOrderIdAsync(companyId, query.OrderId.Value, cancellationToken);
            return MarketplaceToolResult.Ok(
                "ticimax",
                TicimaxGetOrderByOrderIdTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderNumber))
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetOrderByOrderNumberTool, "orderNumber zorunludur.");

            var order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);
            return MarketplaceToolResult.Ok(
                "ticimax",
                TicimaxGetOrderByOrderNumberTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(TicimaxGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<TicimaxProductQuery>(payload) ?? new TicimaxProductQuery();
                var products = await _ticimaxService.GetProductsAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("ticimax", TicimaxGetProductsTool, JsonSerializer.Serialize(products), products.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetProductsTool, ex.Message);
            }
        }

        if (toolName.Equals(TicimaxGetStocksTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxStockQuery>(payload) ?? new TicimaxStockQuery();
            if (!query.HasAnyFilter)
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetStocksTool, "barcode veya productCode zorunludur.");

            try
            {
                var stocks = await _ticimaxService.GetStocksAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("ticimax", TicimaxGetStocksTool, JsonSerializer.Serialize(stocks), stocks.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetStocksTool, ex.Message);
            }
        }

        if (toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IdeasoftOrderQuery>(payload) ?? new IdeasoftOrderQuery();
            return await _ideasoftService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasOrderQuery>(payload) ?? new IkasOrderQuery();

            // Render tarafı çıktıyı List<IkasOrder> olarak okuduğu için her iki yolda da düz liste döner; toplam ayrıca verilir.
            if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            {
                var matches = await _ikasService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);
                return MarketplaceToolResult.Ok("ikas", IkasGetOrdersTool, JsonSerializer.Serialize(matches), matches.Count);
            }

            var orderPage = await _ikasService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok("ikas", IkasGetOrdersTool, JsonSerializer.Serialize(orderPage.Orders), orderPage.Orders.Count)
                with { TotalCount = orderPage.TotalCount };
        }

        if (toolName.Equals(IkasGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<IkasProductQuery>(payload) ?? new IkasProductQuery();
                var products = await _ikasService.GetProductsAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("ikas", IkasGetProductsTool, JsonSerializer.Serialize(products), products.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return MarketplaceToolResult.Fail("ikas", IkasGetProductsTool, ex.Message);
            }
        }

        if (toolName.Equals(IkasGetStocksTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<IkasStockQuery>(payload) ?? new IkasStockQuery();
                var stocks = await _ikasService.GetStocksAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("ikas", IkasGetStocksTool, JsonSerializer.Serialize(stocks), stocks.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return MarketplaceToolResult.Fail("ikas", IkasGetStocksTool, ex.Message);
            }
        }

        if (toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyOrderQuery>(payload) ?? new ShopifyOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderId))
                return MarketplaceToolResult.Fail("shopify", ShopifyGetOrdersTool, "orderId zorunludur.");

            var order = await _shopifyService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "shopify",
                ShopifyGetOrdersTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaOrderQuery>(payload) ?? new HepsiburadaOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderNumber) && string.IsNullOrWhiteSpace(query.PackageNumber))
                return MarketplaceToolResult.Fail("hepsiburada", HepsiburadaGetOrdersTool, "orderNumber veya packageNumber zorunludur.");

            var result = await _hepsiburadaService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "hepsiburada",
                HepsiburadaGetOrdersTool,
                JsonSerializer.Serialize(result),
                result?.Items.Count ?? 0);
        }

        if (toolName.Equals(HepsiburadaGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaQuestionQuery>(payload) ?? new HepsiburadaQuestionQuery();
            return await _hepsiburadaService.GetCustomerQuestionsAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(HepsiburadaAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<HepsiburadaAnswerQuestionRequest>(payload) ?? new HepsiburadaAnswerQuestionRequest();
            return await _hepsiburadaService.AnswerCustomerQuestionAsync(companyId, request, cancellationToken);
        }

        if (toolName.Equals(HepsiburadaGetCustomerQuestionCountsTool, StringComparison.OrdinalIgnoreCase))
            return await _hepsiburadaService.GetCustomerQuestionCountsAsync(companyId, cancellationToken);

        if (toolName.Equals(DhlGetPackageStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<DhlPackageStatusQuery>(payload) ?? new DhlPackageStatusQuery();
                var result = await _dhlCargoService.GetPackageStatusAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("dhlcargo", DhlGetPackageStatusTool, JsonSerializer.Serialize(result), result.Statuses?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("dhlcargo", DhlGetPackageStatusTool, ex.Message);
            }
        }

        if (toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<HepsijetTrackingQuery>(payload) ?? new HepsijetTrackingQuery();
                var result = await _hepsijetCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("hepsijetcargo", HepsijetGetTrackingTool, JsonSerializer.Serialize(result), result.Data?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("hepsijetcargo", HepsijetGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<YurticiTrackingQuery>(payload) ?? new YurticiTrackingQuery();
                var result = await _yurticiCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("yurticicargo", YurticiGetTrackingTool, JsonSerializer.Serialize(result), result.ShippingDeliveryVO?.ShippingDeliveryDetailVO?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("yurticicargo", YurticiGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<ArasTrackingQuery>(payload) ?? new ArasTrackingQuery();
                var result = await _arasCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("arascargo", ArasGetTrackingTool, JsonSerializer.Serialize(result), 1);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("arascargo", ArasGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<SuratTrackingQuery>(payload) ?? new SuratTrackingQuery();
                var result = await _suratCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("suratcargo", SuratGetTrackingTool, JsonSerializer.Serialize(result), result.Gonderiler?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("suratcargo", SuratGetTrackingTool, ex.Message);
            }
        }

        if (IsTrendyolEFaturamTool(toolName))
            return await ExecuteTrendyolEFaturamToolAsync(companyId, toolName, payload, cancellationToken);

        return MarketplaceToolResult.Fail("unknown", toolName, "Marketplace tool bulunamadı.");
    }

    private async Task<MarketplaceToolResult> ExecuteTrendyolEFaturamToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = TrendyolEFaturamService.ProviderCode;

        if (toolName.Equals(TrendyolEFaturamGetTaxPayersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolEFaturamTaxPayerQuery>(payload) ?? new TrendyolEFaturamTaxPayerQuery();
            return await ExecuteTypedAsync(provider, TrendyolEFaturamGetTaxPayersTool,
                () => _trendyolEFaturamService.GetTaxPayersAsync(companyId, query, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TrendyolEFaturamCancelEArchiveTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TrendyolEFaturamCancelEArchiveRequest>(payload) ?? new TrendyolEFaturamCancelEArchiveRequest();
            return await ExecuteTypedAsync(provider, TrendyolEFaturamCancelEArchiveTool,
                () => _trendyolEFaturamService.CancelEArchiveAsync(companyId, request, cancellationToken), _ => 1);
        }

        if (toolName.Equals(TrendyolEFaturamReSendEInvoiceTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TrendyolEFaturamReSendEInvoiceRequest>(payload) ?? new TrendyolEFaturamReSendEInvoiceRequest();
            return await ExecuteTypedAsync(provider, TrendyolEFaturamReSendEInvoiceTool,
                () => _trendyolEFaturamService.ReSendOutgoingEInvoiceAsync(companyId, request, cancellationToken), _ => 1);
        }

        // Kalan tool'lar tek bir faturayı ETTN ile sorgular.
        var invoiceQuery = DeserializeOrDefault<TrendyolEFaturamInvoiceQuery>(payload);
        if (invoiceQuery?.InvoiceUuid is not { } invoiceUuid || invoiceUuid == Guid.Empty)
            return MarketplaceToolResult.Fail(provider, toolName, "invoiceUuid (fatura ETTN) zorunludur.");

        if (toolName.Equals(TrendyolEFaturamGetEArchiveStatusTool, StringComparison.OrdinalIgnoreCase))
            return await ExecuteTypedAsync(provider, TrendyolEFaturamGetEArchiveStatusTool,
                () => _trendyolEFaturamService.GetEArchiveStatusAsync(companyId, invoiceUuid, cancellationToken), _ => 1);

        if (toolName.Equals(TrendyolEFaturamGetEInvoiceStatusTool, StringComparison.OrdinalIgnoreCase))
            return await ExecuteTypedAsync(provider, TrendyolEFaturamGetEInvoiceStatusTool,
                () => _trendyolEFaturamService.GetOutgoingEInvoiceStatusAsync(companyId, invoiceUuid, cancellationToken), _ => 1);

        return await ExecuteTypedAsync(provider, TrendyolEFaturamGetSentReplyTool,
            () => _trendyolEFaturamService.GetSentReplyAsync(companyId, invoiceUuid, cancellationToken), _ => 1);
    }

    /// <summary>
    /// Tipli servis sonucunu modele gidecek JSON'a çevirir; doğrulama veya API hatasını başarısız tool sonucuna dönüştürür.
    /// </summary>
    private static async Task<MarketplaceToolResult> ExecuteTypedAsync<T>(string provider, string toolName, Func<Task<T>> action, Func<T, int?> countResolver)
    {
        try
        {
            var result = await action();
            return MarketplaceToolResult.Ok(provider, toolName, JsonSerializer.Serialize(result), countResolver(result));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MarketplaceToolResult.Fail(provider, toolName, ex.Message);
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Çiçeksepeti
    // ══════════════════════════════════════════════════════════════

    private Task<MarketplaceToolResult> ExecuteCicekSepetiToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = CicekSepetiService.ProviderCode;

        if (toolName.Equals(CicekSepetiGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<CicekSepetiOrderQuery>(payload) ?? new CicekSepetiOrderQuery();
            return ExecuteTypedAsync(provider, CicekSepetiGetOrdersTool,
                () => _cicekSepetiService.GetOrdersAsync(companyId, query, cancellationToken), r => r?.Orders.Count);
        }

        if (toolName.Equals(CicekSepetiGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<CicekSepetiProductQuery>(payload) ?? new CicekSepetiProductQuery();
            return ExecuteTypedAsync(provider, CicekSepetiGetProductsTool,
                () => _cicekSepetiService.GetProductsAsync(companyId, query, cancellationToken), r => r?.Products.Count);
        }

        if (toolName.Equals(CicekSepetiUpdatePriceAndStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<CicekSepetiUpdatePriceAndStockRequest>(payload) ?? new CicekSepetiUpdatePriceAndStockRequest();
            return ExecuteTypedAsync(provider, CicekSepetiUpdatePriceAndStockTool,
                () => _cicekSepetiService.UpdatePriceAndStockAsync(companyId, request, cancellationToken), _ => request.Items?.Count);
        }

        if (toolName.Equals(CicekSepetiGetBatchStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<CicekSepetiBatchStatusQuery>(payload) ?? new CicekSepetiBatchStatusQuery();
            return ExecuteTypedAsync(provider, CicekSepetiGetBatchStatusTool,
                () => _cicekSepetiService.GetBatchStatusAsync(companyId, query.BatchId ?? string.Empty, cancellationToken), r => r?.Items.Count);
        }

        if (toolName.Equals(CicekSepetiGetClaimsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<CicekSepetiClaimQuery>(payload) ?? new CicekSepetiClaimQuery();
            return ExecuteTypedAsync(provider, CicekSepetiGetClaimsTool,
                () => _cicekSepetiService.GetClaimsAsync(companyId, query, cancellationToken), r => r?.Items.Count);
        }

        if (toolName.Equals(CicekSepetiMarkRefundReceivedTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<CicekSepetiRefundReceivedRequest>(payload) ?? new CicekSepetiRefundReceivedRequest();
            return ExecuteTypedAsync(provider, CicekSepetiMarkRefundReceivedTool,
                () => _cicekSepetiService.MarkRefundReceivedAsync(companyId, request, cancellationToken), r => r?.OrderItems.Count);
        }

        if (toolName.Equals(CicekSepetiGetCustomerQuestionsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<CicekSepetiQuestionQuery>(payload) ?? new CicekSepetiQuestionQuery();
            return ExecuteTypedAsync(provider, CicekSepetiGetCustomerQuestionsTool,
                () => _cicekSepetiService.GetCustomerQuestionsAsync(companyId, query, cancellationToken), r => r?.Items.Count);
        }

        if (toolName.Equals(CicekSepetiAnswerCustomerQuestionTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<CicekSepetiAnswerQuestionRequest>(payload) ?? new CicekSepetiAnswerQuestionRequest();
            return ExecuteTypedAsync(provider, CicekSepetiAnswerCustomerQuestionTool,
                () => _cicekSepetiService.AnswerCustomerQuestionAsync(companyId, request, cancellationToken), _ => 1);
        }

        return ExecuteTypedAsync(provider, CicekSepetiGetQuestionActionsTool,
            () => _cicekSepetiService.GetQuestionActionsAsync(companyId, cancellationToken), _ => null);
    }

    private static OpenAiTool BuildCicekSepetiOrdersTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetOrdersTool,
            Description = "Çiçeksepeti siparişlerini alt sipariş (orderItemId) bazında çeker; aynı orderId birden fazla satırda geçebilir. orderNo veya orderItemNo verilmezse startDate ve endDate zorunludur, aralık en fazla 14 gün. Aynı sorgu dakikada bir kez atılabilir. Gerekli ayarlar: api_key, seller_id (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNo"] = new() { Type = "integer", Description = "Ana sipariş numarası (opsiyonel)." },
                    ["orderItemNo"] = new() { Type = "integer", Description = "Alt sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (başlangıçtan en fazla 14 gün sonra)." },
                    ["statusId"] = new() { Type = "integer", Description = "Durum (opsiyonel): 1 Yeni, 2 Hazırlanıyor, 11 Kargoya Verilecek, 5 Kargoya Verildi, 7 Teslim Edildi." },
                    ["isOrderStatusActive"] = new() { Type = "boolean", Description = "Aktif siparişler true, pasifler false (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 100. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildCicekSepetiProductsTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetProductsTool,
            Description = "Çiçeksepeti'ndeki ürünleri listeler (ad, Çiçeksepeti kodu, tedarikçi stok kodu, varyant, stok, fiyat, durum, görseller). Gerekli ayarlar: api_key, seller_id (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["stockCode"] = new() { Type = "string", Description = "Tedarikçi varyant kodu (opsiyonel)." },
                    ["variantName"] = new() { Type = "string", Description = "Varyant adı (opsiyonel)." },
                    ["productStatus"] = new() { Type = "integer", Description = "Durum (opsiyonel): 2 Onay Bekleyen, 3 Satışta, 4 Reddedilen, 5 Satışa Kapalı, 7 Stoğu Tükenen, 8 Kilitli." },
                    ["sortMethod"] = new() { Type = "integer", Description = "Sıralama (opsiyonel): 1/2 ad artan/azalan, 3/4 stok, 5/6 fiyat, 7/8 oluşturulma tarihi." },
                    ["page"] = new() { Type = "integer", Description = "1 tabanlı sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 60. Varsayılan 60." }
                }
            }
        };

    private static OpenAiTool BuildCicekSepetiUpdatePriceAndStockTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiUpdatePriceAndStockTool,
            Description = "Çiçeksepeti'nde ürünlerin stok ve/veya fiyatını tedarikçi stok koduyla günceller (en fazla 200 kalem). Bu bir yazma işlemidir ve satıştaki fiyatı/stoku değiştirir: yalnızca kullanıcı değerleri açıkça onayladıktan sonra çağır. İstek kuyruğa alınır; dönen batchId ile ciceksepeti_get_batch_status çağrılarak sonuç kontrol edilir. Fiyat tek seferde mevcut fiyatın %50'sinin altına indirilemez; listPrice yalnızca salesPrice ile birlikte gönderilir.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek kalemler (en az 1, en fazla 200). stockQuantity veya salesPrice'tan en az biri verilmelidir.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["stockCode"] = new() { Type = "string", Description = "Tedarikçi varyant kodu." },
                                ["stockQuantity"] = new() { Type = "integer", Description = "Yeni stok adedi (opsiyonel)." },
                                ["salesPrice"] = new() { Type = "number", Description = "Yeni satış fiyatı (opsiyonel)." },
                                ["listPrice"] = new() { Type = "number", Description = "Üstü çizili fiyat; yalnızca salesPrice ile birlikte (opsiyonel)." }
                            },
                            Required = ["stockCode"]
                        }
                    }
                },
                Required = ["items"]
            }
        };

    private static OpenAiTool BuildCicekSepetiBatchStatusTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetBatchStatusTool,
            Description = "Çiçeksepeti stok-fiyat veya ürün işleminin kalem bazlı sonucunu getirir (Pending, Processing, Success, Failed, Warning ve hata nedenleri). Aynı batchId dakikada bir kez sorgulanabilir.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["batchId"] = new() { Type = "string", Description = "ciceksepeti_update_price_and_stock çıktısındaki batchId." }
                },
                Required = ["batchId"]
            }
        };

    private static OpenAiTool BuildCicekSepetiClaimsTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetClaimsTool,
            Description = "Çiçeksepeti'nde iade veya değişim talebi gelmiş siparişleri listeler (iade nedeni, iade durumu, kargo bilgisi). Tarih verilmezse son 1 ay döner; aralık en fazla 1 ay. Sipariş tarihi (startDate/endDate) ile iade tarihi (cancellationStartDate/cancellationEndDate) birlikte gönderilemez. Gerekli ayarlar: api_key.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderItemStatusId"] = new() { Type = "integer", Description = "İade durumu (opsiyonel): 20 İade Süreci Başladı, 21 İade Kargoda, 22 İade Tedarikçide, 23 İade Tedarikçi Onayı Bekliyor. Müşteriye geri gönderilecek iadeler için 1 + iade tarih aralığı." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş oluşma tarihi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş oluşma tarihi bitişi (opsiyonel)." },
                    ["cancellationStartDate"] = new() { Type = "string", Format = "date-time", Description = "İptal/iade tarihi başlangıcı (opsiyonel)." },
                    ["cancellationEndDate"] = new() { Type = "string", Format = "date-time", Description = "İptal/iade tarihi bitişi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 100. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildCicekSepetiMarkRefundReceivedTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiMarkRefundReceivedTool,
            Description = "Çiçeksepeti'nde kargosu entegrasyon dışında gelen iade siparişinin tedarikçiye ulaştığını bildirir; yalnızca 'İade Süreci Başladı' durumundaki siparişlerde çalışır ve durumu 'İade Tedarikçide' yapar. Bu bir yazma işlemidir: yalnızca kullanıcı alt sipariş numaralarını açıkça onayladıktan sonra çağır.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderItemIds"] = new()
                    {
                        Type = "array",
                        Description = "Teslim alınan iadelerin alt sipariş numaraları (ciceksepeti_get_claims çıktısındaki orderItemId).",
                        Items = new() { Type = "integer" }
                    }
                },
                Required = ["orderItemIds"]
            }
        };

    private static OpenAiTool BuildCicekSepetiCustomerQuestionsTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetCustomerQuestionsTool,
            Description = "Çiçeksepeti'ndeki ürün sorularını listeler (soru, ürün, verilen cevap, cevaplanma ve yayın durumu). id verilmezse createStartDate ve createEndDate zorunludur, aralık en fazla 32 gün. Cevap bekleyen sorular için answered=false kullan. Gerekli ayarlar: api_key.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["id"] = new() { Type = "string", Description = "Tek soru id'si (opsiyonel)." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün kodu filtresi (opsiyonel)." },
                    ["answered"] = new() { Type = "boolean", Description = "true cevaplanan, false cevaplanmayan; boşsa tümü." },
                    ["createStartDate"] = new() { Type = "string", Format = "date-time", Description = "Soru başlangıç tarihi." },
                    ["createEndDate"] = new() { Type = "string", Format = "date-time", Description = "Soru bitiş tarihi (başlangıçtan en fazla 32 gün sonra)." },
                    ["approve"] = new() { Type = "boolean", Description = "true sitede yayınlanmış, false yayınlanmamış (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." }
                }
            }
        };

    private static OpenAiTool BuildCicekSepetiAnswerCustomerQuestionTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiAnswerCustomerQuestionTool,
            Description = "Çiçeksepeti'nde bir ürün sorusuna işlem uygular. branchActionId: 1 Soru ve Cevabı Yayınla (answer zorunlu), 2 Cevabı Sadece Müşteriye Gönder (answer + branchActionDetailId zorunlu), 3 Uygunsuz İçerik (branchDescription zorunlu), 4 Başka Satıcıya Ait Soru (diğer alanlar boş). Alt türler için ciceksepeti_get_question_actions kullan. Bu bir yazma işlemidir ve cevap müşteriye/siteye yayınlanır: yalnızca kullanıcı işlem türünü ve metni açıkça onayladıktan sonra çağır.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["questionId"] = new() { Type = "string", Description = "Soru id'si (ciceksepeti_get_customer_questions çıktısındaki id)." },
                    ["branchActionId"] = new() { Type = "integer", Description = "İşlem türü: 1, 2, 3 veya 4." },
                    ["answer"] = new() { Type = "string", Description = "Müşteriye verilecek cevap (1 ve 2 için)." },
                    ["branchActionDetailId"] = new() { Type = "integer", Description = "İşlem alt türü (yalnızca 2 için)." },
                    ["branchDescription"] = new() { Type = "string", Description = "Çağrı merkezine not (yalnızca 3 için)." }
                },
                Required = ["questionId", "branchActionId"]
            }
        };

    private static OpenAiTool BuildCicekSepetiQuestionActionsTool()
        => new()
        {
            Type = "function",
            Name = CicekSepetiGetQuestionActionsTool,
            Description = "Çiçeksepeti soru cevaplamada kullanılabilecek işlem türlerini (branchActionId) ve alt türlerini (branchActionDetailId) getirir.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>()
            }
        };

    private static T? DeserializeOrDefault<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static OpenAiTool BuildTrendyolOrdersTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrdersTool,
            Description = "Trendyol siparişlerini çeker (select). Kaç sipariş olduğu soruluyorsa trendyol_get_order_summary kullan. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası (opsiyonel). Doluysa paket bazlı sorgu yapılır." },
                    ["status"] = BuildTrendyolOrderStatusProperty(),
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (opsiyonel, Türkiye saati)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi (opsiyonel); yalnız gün verilirse o gün dahil." },
                    ["dateType"] = BuildTrendyolOrderDateTypeProperty(),
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildTicimaxOrderByOrderIdTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetOrderByOrderIdTool,
            Description = "Ticimax'ta sipariş ID ile tek sipariş çeker. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderId"] = new() { Type = "integer", Description = "Sipariş ID (zorunlu)." }
                },
                Required = ["orderId"]
            }
        };

    private static OpenAiTool BuildShopifyOrdersTool()
        => new()
        {
            Type = "function",
            Name = ShopifyGetOrdersTool,
            Description = "Shopify'da orderId ile tek sipariş çeker (select). Gerekli ayarlar: shop, access_token, api_version.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderId"] = new() { Type = "string", Description = "Shopify GraphQL Order ID (zorunlu). Örn: gid://shopify/Order/123456789" }
                },
                Required = ["orderId"]
            }
        };

    private static OpenAiTool BuildIdeasoftOrdersTool()
        => new()
        {
            Type = "function",
            Name = IdeasoftGetOrdersTool,
            Description = "Ideasoft siparişlerini çeker (select). Gerekli ayarlar: siteurl, access_token.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["status"] = new() { Type = "string", Description = "Sipariş durumu (opsiyonel)." },
                    ["paymentStatus"] = new() { Type = "string", Description = "Ödeme durumu (opsiyonel). Varsayılan success." },
                    ["startCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma başlangıç tarihi (opsiyonel)." },
                    ["endCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildBeymenOrdersTool()
        => new()
        {
            Type = "function",
            Name = BeymenGetOrdersTool,
            Description = "Beymen siparişlerini çeker (select). Gerekli ayarlar: api_key (client_id), api_secret (client_secret), siteurl (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["shipmentStatus"] = new() { Type = "string", Description = "Gönderi durumu (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildBeymenCustomerQuestionsTool()
        => new()
        {
            Type = "function",
            Name = BeymenGetCustomerQuestionsTool,
            Description = "Beymen'deki müşteri ürün sorularını listeler (soru metni, ürün/model/renk/marka, durum, verilen cevap, son cevaplama tarihi). Çıktıdaki status sayısaldır: 0=PendingResponse (cevap bekliyor), 1=IssueReported (sorun bildirildi), 2=Rejected (reddedildi), 3=PendingPlatformReview (Beymen kontrolü bekleniyor), 4=MerchantResponded (satıcı cevapladı), 5=PlatformResponded (Beymen cevapladı). Cevap bekleyen sorular için status=PendingResponse kullan. Gerekli ayarlar: api_key, api_secret, siteurl (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["status"] = new() { Type = "string", Enum = ["PendingResponse", "IssueReported", "Rejected", "PendingPlatformReview", "MerchantResponded", "PlatformResponded"], Description = "Soru durumu (opsiyonel)." },
                    ["productName"] = new() { Type = "string", Description = "Ürün adı filtresi (opsiyonel)." },
                    ["modelCode"] = new() { Type = "string", Description = "Ürün model kodu filtresi (opsiyonel)." },
                    ["color"] = new() { Type = "string", Description = "Renk filtresi (opsiyonel)." },
                    ["brandName"] = new() { Type = "string", Description = "Marka adı filtresi (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Soru başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Soru bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 100. Varsayılan 10." }
                }
            }
        };

    private static OpenAiTool BuildBeymenAnswerCustomerQuestionTool()
        => new()
        {
            Type = "function",
            Name = BeymenAnswerCustomerQuestionTool,
            Description = "Beymen'de cevap bekleyen (PendingResponse) bir müşteri sorusunu yanıtlar. Bu bir yazma işlemidir ve yanıt müşteriye yayınlanır: yalnızca kullanıcı yanıt metnini açıkça onayladıktan sonra çağır. Gerekli ayarlar: api_key, api_secret, siteurl (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["questionId"] = new() { Type = "integer", Description = "Yanıtlanacak sorunun id değeri (beymen_get_customer_questions çıktısındaki id)." },
                    ["answer"] = new() { Type = "string", Description = "Müşteriye gösterilecek yanıt metni." }
                },
                Required = ["questionId", "answer"]
            }
        };

    private static OpenAiTool BuildBeymenReportQuestionIssueTool()
        => new()
        {
            Type = "function",
            Name = BeymenReportQuestionIssueTool,
            Description = "Beymen'de bir müşteri sorusu için sorun bildirir (örn. uygunsuz içerik); soru Beymen incelemesine gönderilir ve IssueReported durumuna geçer. Bu bir yazma işlemidir: yalnızca kullanıcı sorun bildirme nedenini açıkça onayladıktan sonra çağır. Gerekli ayarlar: api_key, api_secret, siteurl (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["questionId"] = new() { Type = "integer", Description = "Sorun bildirilecek sorunun id değeri (beymen_get_customer_questions çıktısındaki id)." },
                    ["reportReason"] = new() { Type = "string", Description = "Sorun bildirme nedeni (örn. 'Soru uygunsuz içerik barındırıyor.')." }
                },
                Required = ["questionId", "reportReason"]
            }
        };

    private static OpenAiTool BuildModanisaOrdersTool()
        => new()
        {
            Type = "function",
            Name = ModanisaGetOrdersTool,
            Description = "Modanisa siparişlerini çeker (sipariş no, ödeme durumu, tarih, ürün satırları: ürün adı, barkod, varyant, renk/beden, fiyat, adet, durum). Tarih aralığı en fazla 7 gündür; tarih verilmezse son 7 gün sorgulanır. Tarih biçimi yyyy-MM-dd HH:mm:ss. Gerekli ayarlar: username, password, integrator_name (opsiyonel), base_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["startDateTime"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDateTime"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel, başlangıçtan en fazla 7 gün sonra)." },
                    ["orderId"] = new() { Type = "integer", Description = "Sipariş numarası (opsiyonel)." },
                    ["paymentStatus"] = new() { Type = "string", Enum = ["approved", "pending", "rejected"], Description = "Ödeme durumu (opsiyonel)." },
                    ["dateType"] = new() { Type = "string", Enum = ["order", "payment"], Description = "Tarih filtresi sipariş mi ödeme tarihine mi uygulanır (opsiyonel)." },
                    ["sort"] = new() { Type = "string", Enum = ["ASC", "DESC"], Description = "Tarih sıralaması (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildModanisaProductsTool()
        => new()
        {
            Type = "function",
            Name = ModanisaGetProductsTool,
            Description = "Modanisa'ya gönderilen ürünleri listeler: gönderim durumu (CREATE_PRODUCT_SUCCESS / CREATE_PRODUCT_ERROR), hata mesajları, Modanisa ürün/varyant id, varyant barkodu ve stok. Gerekli ayarlar: username, password, integrator_name (opsiyonel), base_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["productId"] = new() { Type = "string", Description = "Tedarikçi ürün kodu (opsiyonel)." },
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (opsiyonel)." },
                    ["requestId"] = new() { Type = "integer", Description = "Modanisa takip kodu (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Gönderim tarihi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Gönderim tarihi bitişi (opsiyonel)." },
                    ["approve"] = new() { Type = "boolean", Description = "Onay durumu filtresi (opsiyonel)." },
                    ["productType"] = new() { Type = "string", Enum = ["api", "all"], Description = "api: yalnızca API ile gönderilenler (varsayılan), all: tümü." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası (1 tabanlı). Varsayılan 1." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildModanisaUpdatePriceTool()
        => new()
        {
            Type = "function",
            Name = ModanisaUpdatePriceTool,
            Description = "Modanisa'da varyant kodu veya barkod bazlı satış fiyatı (ve opsiyonel üstü çizili fiyat) günceller. Bu bir yazma işlemidir ve ürünün satıştaki fiyatını değiştirir: yalnızca kullanıcı ürünleri ve yeni fiyatları açıkça onayladıktan sonra çağır. oldPrice verilirse price'tan büyük olmalıdır. İşlem asenkron çalışır ve batchId döner. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek kalemler (en az 1). Her kalemde variantId veya barcode'dan biri zorunlu.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["variantId"] = new() { Type = "string", Description = "Tedarikçi varyant kodu." },
                                ["barcode"] = new() { Type = "string", Description = "Ürünün barkodlarından herhangi biri." },
                                ["price"] = new() { Type = "number", Description = "Yeni satış fiyatı (zorunlu)." },
                                ["oldPrice"] = new() { Type = "number", Description = "Üstü çizili fiyat (opsiyonel)." }
                            },
                            Required = ["price"]
                        }
                    }
                },
                Required = ["items"]
            }
        };

    private static OpenAiTool BuildModanisaUpdateStockTool()
        => new()
        {
            Type = "function",
            Name = ModanisaUpdateStockTool,
            Description = "Modanisa'da varyant kodu veya barkod bazlı stok adedi günceller. Bu bir yazma işlemidir ve ürünün satılabilir stokunu değiştirir: yalnızca kullanıcı ürünleri ve yeni adetleri açıkça onayladıktan sonra çağır. İşlem asenkron çalışır ve batchId döner. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek kalemler (en az 1). Her kalemde variantId veya barcode'dan biri zorunlu.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["variantId"] = new() { Type = "string", Description = "Tedarikçi varyant kodu." },
                                ["barcode"] = new() { Type = "string", Description = "Varyant barkodu." },
                                ["quantity"] = new() { Type = "integer", Description = "Yeni stok adedi (zorunlu, 0 veya büyük)." }
                            },
                            Required = ["quantity"]
                        }
                    }
                },
                Required = ["items"]
            }
        };

    private static OpenAiTool BuildBoynerOrdersTool()
        => new()
        {
            Type = "function",
            Name = BoynerGetOrdersTool,
            Description = "Boyner siparişlerini çeker (select). Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret), user_agent (opsiyonel), base_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["status"] = new() { Type = "string", Description = "Paket durumu (opsiyonel). Örn: Created, Picking, Shipped." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildBoynerProductStockTool()
        => new()
        {
            Type = "function",
            Name = BoynerGetProductStockTool,
            Description = "Boyner'de bir ürünün stok ve fiyat bilgisini barkod veya ürün kodu ile çeker. Ürün kodu verilirse tüm varyantlar (beden/renk) ve toplam stok döner. Stok sorularında öncelikli olarak bu tool kullanılmalıdır. Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Ürün barkodu. barcode veya productCode alanlarından en az biri zorunludur." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün kodu (model kodu veya stok kodu). barcode veya productCode alanlarından en az biri zorunludur." }
                }
            }
        };

    private static OpenAiTool BuildBoynerProductsTool()
        => new()
        {
            Type = "function",
            Name = BoynerGetProductsTool,
            Description = "Boyner'deki ürünleri stok (quantity) ve fiyat (salePrice, listPrice) bilgileriyle listeler. Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Barkod (opsiyonel)." },
                    ["stockCode"] = new() { Type = "string", Description = "Stok kodu (opsiyonel)." },
                    ["productMainId"] = new() { Type = "string", Description = "Ana ürün kodu (opsiyonel)." },
                    ["isApproved"] = new() { Type = "boolean", Description = "Onaylı ürün filtresi (opsiyonel)." },
                    ["isOnSale"] = new() { Type = "boolean", Description = "Satıştaki ürün filtresi (opsiyonel)." },
                    ["isArchived"] = new() { Type = "boolean", Description = "Arşivlenmiş ürün filtresi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 200. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildBoynerBatchRequestResultTool()
        => new()
        {
            Type = "function",
            Name = BoynerGetBatchRequestResultTool,
            Description = "Boyner stok/fiyat güncellemesinin batch sonucunu (satır bazlı başarı/hata) çeker. Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["batchRequestId"] = new() { Type = "string", Description = "Güncelleme isteğinden dönen batchRequestId (zorunlu)." }
                },
                Required = ["batchRequestId"]
            }
        };

    private static OpenAiTool BuildTicimaxOrderByOrderNumberTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetOrderByOrderNumberTool,
            Description = "Ticimax'ta sipariş numarası ile tek sipariş çeker. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." }
                },
                Required = ["orderNumber"]
            }
        };

    private static OpenAiTool BuildTicimaxProductsTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetProductsTool,
            Description = "Ticimax'tan ürün kartlarını varyasyonları (stok adedi, satış/indirimli fiyat, beden/renk) ile birlikte çeker. Ürün bilgisi sorulduğunda kullan. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["productCardId"] = new() { Type = "integer", Description = "Ürün kartı ID (opsiyonel)." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün (stok) kodu (opsiyonel)." },
                    ["barcode"] = new() { Type = "string", Description = "Barkod (opsiyonel)." },
                    ["isActive"] = new() { Type = "boolean", Description = "Sadece aktif (true) / pasif (false) ürünler. Boşsa tümü." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." }
                }
            }
        };

    private static OpenAiTool BuildTicimaxStocksTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetStocksTool,
            Description = "Ticimax'ta barkod veya ürün koduna göre stok durumunu çeker. Müşteri bir ürünün stokta olup olmadığını sorduğunda kullan. "
                + "Ürünün tüm varyasyonları (beden/renk) döner; aranan varyasyon isMatched=true ile işaretlidir. "
                + "Aranan varyasyon tükendiyse stokta olan diğer varyasyonları öner. barcode veya productCode'dan en az biri zorunludur. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Ürün barkodu (örn. 8690000000001)." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün (stok) kodu." }
                }
            }
        };

    /// <summary>
    /// Tarihli listede tarih sipariş tarihidir: Trendyol'un filtresi paketin son hareketine baktığından liste, sipariş
    /// özetiyle aynı sayıyı verecek biçimde süzülür. Bir duruma geçiş tarihine ya da son harekete göre liste yalnız açıkça
    /// istenirse alınır.
    /// </summary>
    private async Task<TrendyolOrderResponse?> ListTrendyolOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken)
    {
        var isSingleOrder = !string.IsNullOrWhiteSpace(query.OrderNumber) || !string.IsNullOrWhiteSpace(query.PackageNumber);
        var hasDate = query.StartDate.HasValue || query.EndDate.HasValue;

        if (hasDate && !isSingleOrder && !query.IsByLastMovement)
            return await _trendyolService.GetOrdersByOrderDateAsync(companyId, query, cancellationToken);

        return await _trendyolService.GetOrdersAsync(companyId, query with { Size = ExtraClampPageSize(query.Size, 50, TrendyolOrderMaxPageSize) }, cancellationToken);
    }

    private static OpenAiTool BuildTrendyolOrdersByDateTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrdersByDateTool,
            Description = "Trendyol siparişlerini verildikleri tarihe göre listeler (en yeni önce); totalElements paket sayısıdır. "
                + "isTruncated=true ise liste eksiktir, aralığı daraltmasını öner. Kaç sipariş olduğu soruluyorsa "
                + "trendyol_get_order_summary kullan. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (zorunlu, Türkiye saati)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi (zorunlu); yalnız gün verilirse o gün dahil." },
                    ["status"] = BuildTrendyolOrderStatusProperty(),
                    ["dateType"] = BuildTrendyolOrderDateTypeProperty(),
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                },
                Required = ["startDate", "endDate"]
            }
        };

    private static OpenAiPropertyDefinition BuildTrendyolOrderStatusProperty()
        => new()
        {
            Type = "string",
            Enum = ["Awaiting", "Created", "Picking", "Invoiced", "Shipped", "AtCollectionPoint", "Delivered", "UnDelivered", "Returned", "Cancelled", "UnSupplied", "UnPacked"],
            Description = "Sipariş durumu (opsiyonel); boşsa tümü. Cancelled, tedarik edilemeyenleri (UnSupplied) de kapsar."
        };

    private static OpenAiPropertyDefinition BuildTrendyolOrderDateTypeProperty()
        => new()
        {
            Type = "string",
            Enum = [TrendyolOrderQuery.OrderDateType, TrendyolOrderQuery.StatusDateType, TrendyolOrderQuery.LastMovementDateType],
            Description = "Tarihler neye uygulansın: orderDate siparişin verildiği tarih (varsayılan); statusDate paketin status durumuna geçtiği tarih, "
                + "\"bugün faturalananlar\", \"bugün kargoya verilenler\", \"dün teslim edilenler\" gibi sorularda, status zorunlu; paket sonradan başka "
                + "duruma geçmiş olsa da listelenir (bugün faturalanıp kargoya verilen gibi), kayıtta güncel durumu yazar; lastMovement paketin son hareketi."
        };

    private static OpenAiTool BuildTrendyolOrderByOrderNumberTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrderByOrderNumberTool,
            Description = "Trendyol'da sipariş numarasına göre sipariş çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." }
                },
                Required = ["orderNumber"]
            }
        };

    private static OpenAiTool BuildTrendyolOrderByPackageNumberTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrderByPackageNumberTool,
            Description = "Trendyol'da paket numarasına göre sipariş/paket çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası (zorunlu)." }
                },
                Required = ["packageNumber"]
            }
        };

    private static OpenAiTool BuildTrendyolProductsInventoryTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetProductsInventoryTool,
            Description = "Trendyol'daki onaylı ürünleri stok (quantity) ve fiyat (salePrice, listPrice) bilgileriyle listeler. Filtre verilmezse tüm onaylı ürünler sayfalı döner; belirli ürün için barcode, barcodes, productCode, stockCode veya contentId ver. Yanıttaki totalElements/totalPages ile sonraki sayfaları iste; page × size en fazla 10.000, ötesi için nextPageToken kullan. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu. Tek bir beden/renk varyantını döner." },
                    ["barcodes"] = new() { Type = "string", Description = "Virgülle ayrılmış barkod listesi, en fazla 50." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün (model) kodu (productMainId). Ürünün tüm varyantlarını döner." },
                    ["stockCode"] = new() { Type = "string", Description = "Satıcı stok kodu." },
                    ["contentId"] = new() { Type = "string", Description = "Trendyol içerik (ürün) id değeri." },
                    ["status"] = new() { Type = "string", Enum = ["archived", "blacklisted", "locked", "onSale", "notOnSale"], Description = "Ürün durumu (opsiyonel). Satıştaki ürünler için onSale." },
                    ["orderByDirection"] = new() { Type = "string", Enum = ["ASC", "DESC"], Description = "Oluşturma tarihine göre sıralama. DESC en yeniden eskiye." },
                    ["nextPageToken"] = new() { Type = "string", Description = "10.000 kaydı aşan listelerde önceki yanıttaki nextPageToken." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 100. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildTrendyolUpdatePriceAndInventoryTool()
        => new()
        {
            Type = "function",
            Name = TrendyolUpdatePriceAndInventoryTool,
            Description = "Trendyol'da barkod bazlı stok ve/veya fiyat günceller. Bu bir yazma işlemidir ve ürünün satıştaki stok/fiyatını değiştirir: yalnızca kullanıcı barkodları ve yeni değerleri açıkça onayladıktan sonra çağır. Her kalemde yalnızca değişecek alanları gönder; salePrice listPrice'tan büyük olamaz, quantity en fazla 20000, istek başına en fazla 1000 kalem. Aynı istek 15 dakika içinde tekrar gönderilemez. İşlem asenkron çalışır ve batchRequestId döner; sonucu trendyol_get_batch_request_result ile kontrol et. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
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
                                ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (zorunlu)." },
                                ["quantity"] = new() { Type = "integer", Description = "Yeni satılabilir stok adedi (0-20000)." },
                                ["salePrice"] = new() { Type = "number", Description = "Yeni satış fiyatı (TSF)." },
                                ["listPrice"] = new() { Type = "number", Description = "Yeni liste fiyatı (PSF, üstü çizili fiyat)." }
                            },
                            Required = ["barcode"]
                        }
                    }
                },
                Required = ["items"]
            }
        };

    private static OpenAiTool BuildTrendyolBatchRequestResultTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetBatchRequestResultTool,
            Description = "Trendyol toplu işleminin (ör. trendyol_update_price_and_inventory) kalem bazlı sonucunu çeker: her kalem için status (IN_PROGRESS, SUCCESS, FAILED) ve failureReasons. Stok/fiyat güncellemesinde batch seviyesinde status dönmez, kalem status'larına bak. Sonuçlar işlemden sonra 4 saat görüntülenebilir. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["batchRequestId"] = new() { Type = "string", Description = "Güncelleme isteğinin döndürdüğü batchRequestId (zorunlu)." }
                },
                Required = ["batchRequestId"]
            }
        };

    private static OpenAiTool BuildTrendyolProductByBarcodeTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetProductByBarcodeTool,
            Description = "Trendyol'da barkoda göre ürünün temel bilgilerini (onay durumu, arşiv durumu, contentId, listingId) çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Ürün barkodu (zorunlu)." }
                },
                Required = ["barcode"]
            }
        };

    private static OpenAiTool BuildTrendyolCustomerQuestionsTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetCustomerQuestionsTool,
            Description = "Trendyol'daki müşteri ürün sorularını listeler (soru metni, ürün, durum, verilen cevap). Cevap bekleyen sorular için status=WAITING_FOR_ANSWER kullan. Tarih verilmezse son 1 hafta döner; tarih aralığı en fazla 14 gün olabilir. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["status"] = new() { Type = "string", Enum = ["WAITING_FOR_ANSWER", "ANSWERED", "REPORTED", "REJECTED", "UNANSWERED"], Description = "Soru durumu (opsiyonel)." },
                    ["barcode"] = new() { Type = "string", Description = "Yalnızca bu barkoda ait ürünün soruları (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["orderByField"] = new() { Type = "string", Enum = ["CreatedDate", "LastModifiedDate"], Description = "Sıralama alanı. Varsayılan CreatedDate." },
                    ["orderByDirection"] = new() { Type = "string", Enum = ["ASC", "DESC"], Description = "Sıralama yönü. Varsayılan DESC (yeniden eskiye)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 50. Varsayılan 20." }
                }
            }
        };

    private static OpenAiTool BuildTrendyolAnswerCustomerQuestionTool()
        => new()
        {
            Type = "function",
            Name = TrendyolAnswerCustomerQuestionTool,
            Description = "Trendyol'da cevap bekleyen (WAITING_FOR_ANSWER) bir müşteri sorusunu cevaplar. Bu bir yazma işlemidir ve cevap müşteriye yayınlanır: yalnızca kullanıcı cevap metnini açıkça onayladıktan sonra çağır. Metin 10-2000 karakter olmalıdır. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["questionId"] = new() { Type = "integer", Description = "Cevaplanacak sorunun id değeri (trendyol_get_customer_questions çıktısındaki id)." },
                    ["text"] = new() { Type = "string", Description = "Müşteriye gösterilecek cevap metni (10-2000 karakter)." }
                },
                Required = ["questionId", "text"]
            }
        };

    private static OpenAiTool BuildTrendyolClaimsTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetClaimsTool,
            Description = "Trendyol'da müşterilerin iade talebi oluşturduğu siparişleri (iade paketleri) listeler: iade nedeni, iade kalemi durumu, kargo takip bilgisi. Satıcı aksiyonu bekleyen iadeler için claimItemStatus=WaitingInAction kullan. claimIds verilirse diğer filtreler yok sayılır. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["claimIds"] = new() { Type = "string", Description = "Virgülle ayrılmış iade paketi id listesi (opsiyonel)." },
                    ["claimItemStatus"] = new() { Type = "string", Enum = ["Created", "WaitingInAction", "Accepted", "Cancelled", "Rejected", "Unresolved", "InAnalysis", "WaitingFraudCheck"], Description = "İade kalemi durumu (opsiyonel)." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "İade oluşturma tarihi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "İade oluşturma tarihi bitişi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 50. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildTrendyolApproveClaimItemsTool()
        => new()
        {
            Type = "function",
            Name = TrendyolApproveClaimItemsTool,
            Description = "Trendyol'da WaitingInAction durumundaki iade kalemlerini onaylar. Bu bir yazma işlemidir: yalnızca kullanıcı onayladıktan sonra çağır. claimId ve claimLineItemIds değerlerini trendyol_get_claims çıktısından al (id ve items[].claimItems[].id). Onaylanan kalemler WaitingFraudCheck üzerinden Accepted durumuna geçer. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["claimId"] = new() { Type = "string", Description = "İade paketi id değeri (zorunlu)." },
                    ["claimLineItemIds"] = new()
                    {
                        Type = "array",
                        Items = new() { Type = "string" },
                        Description = "Onaylanacak iade kalemi id listesi (zorunlu, en az 1)."
                    }
                },
                Required = ["claimId", "claimLineItemIds"]
            }
        };

    private static OpenAiTool BuildIkasOrdersTool()
        => new()
        {
            Type = "function",
            Name = IkasGetOrdersTool,
            Description = "İkas siparişlerini çeker (select); sipariş, gönderim ve ödeme durumuna göre süzülebilir. Dönem toplamı için ikas_get_sales_summary kullan. Gerekli ayarlar: store_name, api_key, api_secret. Opsiyonel: api_version.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["customerEmail"] = new() { Type = "string", Description = "Müşteri e-posta (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["orderStatuses"] = BuildIkasStatusFilter<OrderStatusEnum>("Sipariş durumu (opsiyonel), örn. REFUND_REQUESTED iade talepleri, CANCELLED iptaller."),
                    ["orderPackageStatuses"] = BuildIkasStatusFilter("Gönderim durumu (opsiyonel), örn. UNFULFILLED kargolanmayı bekleyenler, FULFILLED kargodakiler.", IkasOrderPackageStatusCodes),
                    ["orderPaymentStatuses"] = BuildIkasStatusFilter<OrderPaymentStatusEnum>("Ödeme durumu (opsiyonel), örn. WAITING ödeme bekleyenler."),
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildIkasProductsTool()
        => new()
        {
            Type = "function",
            Name = IkasGetProductsTool,
            Description = "İkas'ta ürün arar; varyantları (renk/beden), satış/indirimli fiyatı ve depo bazlı stok adediyle döner. Ürün, fiyat veya belirli bir ürünün stoğu sorulduğunda kullan. Gerekli ayarlar: store_name, api_key, api_secret.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["search"] = new() { Type = "string", Description = "Serbest metin arama (ürün adı, örn. 'kırmızı elbise')." },
                    ["sku"] = new() { Type = "string", Description = "Varyant SKU (tam eşleşme)." },
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (tam eşleşme)." },
                    ["productId"] = new() { Type = "string", Description = "İkas ürün ID." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 50." }
                }
            }
        };

    private static OpenAiTool BuildIkasStocksTool()
        => new()
        {
            Type = "function",
            Name = IkasGetStocksTool,
            Description = "İkas'ta barkod veya ürün kodu (SKU) ile varyant stoğunu depo dağılımıyla çeker. Stok sorulduğunda kullan; kullanıcının verdiği barkod/ürün kodlarını codes'a yaz, hangisi olduğunu ayırt etme. Kod yoksa ve kritik/azalan stok soruluyorsa sadece maxStockCount ver (örn. 'stoğu 5'in altında olanlar' → 5). Ürün adıyla sorgu için ikas_get_products kullan. Gerekli ayarlar: store_name, api_key, api_secret.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["codes"] = new()
                    {
                        Type = "array",
                        Items = new() { Type = "string" },
                        Description = "Barkod veya ürün kodu listesi (en fazla 50). codes veya maxStockCount alanlarından en az biri zorunludur."
                    },
                    ["maxStockCount"] = new() { Type = "number", Description = "Yalnızca toplam stoğu bu değere eşit veya altında olan varyantlar (opsiyonel)." },
                    ["stockLocationId"] = new() { Type = "string", Description = "Stoğu yalnızca bu depo için hesapla (opsiyonel)." },
                    ["limit"] = new() { Type = "integer", Description = "Dönülecek en fazla varyant. Varsayılan 50, en fazla 200." }
                }
            }
        };

    private static OpenAiTool BuildHepsiburadaOrdersTool()
        => new()
        {
            Type = "function",
            Name = HepsiburadaGetOrdersTool,
            Description = "Hepsiburada siparişlerini çeker (select). Gerekli ayarlar: seller_id, api_key, user_agent.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası. orderNumber veya packageNumber alanlarından en az biri zorunludur." },
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası. orderNumber veya packageNumber alanlarından en az biri zorunludur." }
                }
            }
        };

    private static OpenAiTool BuildHepsiburadaCustomerQuestionsTool()
        => new()
        {
            Type = "function",
            Name = HepsiburadaGetCustomerQuestionsTool,
            Description = "Hepsiburada Satıcıya Sor müşteri sorularını listeler (soru metni, ürün/sipariş bilgisi, durum, son cevap tarihi expireDate). Cevap bekleyen sorular için status=WaitingForAnswer kullan; satıcının cevap süresi 1 iş günüdür. Gerekli ayarlar: seller_id, api_key, user_agent.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["status"] = new() { Type = "string", Description = "Soru durumu (opsiyonel): WaitingForAnswer, Answered, Rejected veya AutoClosed. Birden fazla durum virgülle ayrılır (örn. \"WaitingForAnswer,Answered\")." },
                    ["source"] = new() { Type = "integer", Description = "Soru kaynağı (opsiyonel): 1 siparişle ilgili değil, 2 siparişle ilgili. Boşsa hepsi." },
                    ["subject"] = new() { Type = "string", Description = "Sorunun konusu (opsiyonel)." },
                    ["search"] = new() { Type = "string", Description = "Soru metninde aranacak ifade (opsiyonel)." },
                    ["issueNumber"] = new() { Type = "integer", Description = "Tek bir sorunun numarası (opsiyonel)." },
                    ["minCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonra oluşturulan sorular (opsiyonel)." },
                    ["maxCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar oluşturulan sorular (opsiyonel)." },
                    ["minModifiedAt"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihten sonra değiştirilen sorular (opsiyonel)." },
                    ["maxModifiedAt"] = new() { Type = "string", Format = "date-time", Description = "Bu tarihe kadar değiştirilen sorular (opsiyonel)." },
                    ["sortBy"] = new() { Type = "string", Enum = ["CreatedAt", "ModifiedAt"], Description = "Sıralama alanı. Varsayılan CreatedAt." },
                    ["desc"] = new() { Type = "boolean", Description = "Azalan sıralama. Varsayılan true (yeniden eskiye)." },
                    ["page"] = new() { Type = "integer", Description = "1 tabanlı sayfa numarası. Varsayılan 1." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu, en fazla 100. Varsayılan 25." }
                }
            }
        };

    private static OpenAiTool BuildHepsiburadaAnswerCustomerQuestionTool()
        => new()
        {
            Type = "function",
            Name = HepsiburadaAnswerCustomerQuestionTool,
            Description = "Hepsiburada Satıcıya Sor'da cevap bekleyen (WaitingForAnswer) bir müşteri sorusunu cevaplar. Bu bir yazma işlemidir ve cevap müşteriye yayınlanır: yalnızca kullanıcı cevap metnini açıkça onayladıktan sonra çağır. Metin en fazla 2000 karakter olmalıdır; süresi (expireDate) dolmuş sorular cevaplanamaz. Gerekli ayarlar: seller_id, api_key, user_agent.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["issueNumber"] = new() { Type = "integer", Description = "Cevaplanacak sorunun numarası (hepsiburada_get_customer_questions çıktısındaki number)." },
                    ["answer"] = new() { Type = "string", Description = "Müşteriye gösterilecek cevap metni (en fazla 2000 karakter)." }
                },
                Required = ["issueNumber", "answer"]
            }
        };

    private static OpenAiTool BuildHepsiburadaCustomerQuestionCountsTool()
        => new()
        {
            Type = "function",
            Name = HepsiburadaGetCustomerQuestionCountsTool,
            Description = "Hepsiburada Satıcıya Sor sorularının durum bazlı sayılarını çeker (kaç soru cevap bekliyor, kaçı cevaplandı vb.). Parametre almaz. Gerekli ayarlar: seller_id, api_key, user_agent.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>()
            }
        };

    private static OpenAiTool BuildDhlPackageStatusTool()
        => new()
        {
            Type = "function",
            Name = DhlGetPackageStatusTool,
            Description = "DHL Kargo gönderi durumunu çeker. Gerekli ayarlar: api_key, api_secret, customer_code, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["shipmentId"] = new() { Type = "string", Description = "DHL gönderi (takip) numarası ya da referans numarası (zorunlu). Kullanıcının verdiği numara olduğu gibi yazılır." }
                },
                Required = ["shipmentId"]
            }
        };

    private static OpenAiTool BuildHepsijetTrackingTool()
        => new()
        {
            Type = "function",
            Name = HepsijetGetTrackingTool,
            Description = "Hepsijet gönderi takip bilgisini barkod ile çeker. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Takip sorgusunda kullanılacak gönderi barkodu (zorunlu)." }
                },
                Required = ["barcode"]
            }
        };

    private static OpenAiTool BuildYurticiTrackingTool()
        => new()
        {
            Type = "function",
            Name = YurticiGetTrackingTool,
            Description = "Yurtiçi Kargo gönderi takip bilgisini çeker. Gerekli ayarlar: username, password, ws_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["cargoBarcode"] = new() { Type = "string", Description = "Yurtiçi takipte kullanılacak kargo barkodu (zorunlu)." }
                },
                Required = ["cargoBarcode"]
            }
        };

    private static OpenAiTool BuildArasTrackingTool()
        => new()
        {
            Type = "function",
            Name = ArasGetTrackingTool,
            Description = "Aras Kargo gönderi takip bilgisini çeker. Gerekli ayarlar: username, password, customer_code, ws_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["trackingNumber"] = new() { Type = "string", Description = "Aras takip numarası (opsiyonel, öncelikli)." },
                    ["integrationCode"] = new() { Type = "string", Description = "Aras entegrasyon kodu (opsiyonel)." }
                }
            }
        };

    private static OpenAiTool BuildSuratTrackingTool()
        => new()
        {
            Type = "function",
            Name = SuratGetTrackingTool,
            Description = "Sürat Kargo gönderi takip bilgisini referenceId (WebSiparisKodu) ile çeker. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["referenceId"] = new() { Type = "string", Description = "Sürat takipte kullanılacak referenceId/WebSiparisKodu (zorunlu)." }
                },
                Required = ["referenceId"]
            }
        };

    private static OpenAiTool BuildTrendyolEFaturamTaxPayersTool()
        => new()
        {
            Type = "function",
            Name = TrendyolEFaturamGetTaxPayersTool,
            Description = "Trendyol E-Faturam'da bir VKN/TCKN'nin e-fatura mükellefi olup olmadığını ve posta kutusu etiketlerini (alias) sorgular. Sonuç boşsa alıcı e-fatura mükellefi değildir ve e-arşiv fatura kesilir; doluysa e-fatura kesilir ve alias targetAlias olarak kullanılır. Gerekli ayarlar: email, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["taxId"] = new() { Type = "string", Description = "10 haneli VKN veya 11 haneli TCKN." },
                    ["showDeleted"] = new() { Type = "boolean", Description = "true ise silinmiş etiketleri de getirir (opsiyonel)." }
                },
                Required = ["taxId"]
            }
        };

    private static OpenAiTool BuildTrendyolEFaturamEArchiveStatusTool()
        => BuildTrendyolEFaturamInvoiceQueryTool(
            TrendyolEFaturamGetEArchiveStatusTool,
            "Trendyol E-Faturam'da bir e-arşiv faturanın durumunu ETTN ile getirir. " + TrendyolEFaturamStatusLegend + " gibStatus: REPORTED (GİB'e raporlandı) / READY_TO_BE_REPORTED (raporlanmayı bekliyor).");

    private static OpenAiTool BuildTrendyolEFaturamEInvoiceStatusTool()
        => BuildTrendyolEFaturamInvoiceQueryTool(
            TrendyolEFaturamGetEInvoiceStatusTool,
            "Trendyol E-Faturam'da bir giden e-faturanın durumunu ETTN ile getirir. " + TrendyolEFaturamStatusLegend);

    private static OpenAiTool BuildTrendyolEFaturamSentReplyTool()
        => BuildTrendyolEFaturamInvoiceQueryTool(
            TrendyolEFaturamGetSentReplyTool,
            "Trendyol E-Faturam'da giden bir ticari e-faturaya alıcının verdiği yanıtı getirir. responseType: APPROVED (kabul), AUTO_APPROVED (süre dolunca otomatik kabul), DENIED (red), RETURNED (iade); red/iade gerekçesi note alanındadır.");

    private static OpenAiTool BuildTrendyolEFaturamCancelEArchiveTool()
        => new()
        {
            Type = "function",
            Name = TrendyolEFaturamCancelEArchiveTool,
            Description = "Trendyol E-Faturam'da bir e-arşiv faturayı iptal eder. Bu geri alınamaz bir yazma işlemidir: yalnızca kullanıcı iptal edilecek faturayı (ETTN/fatura no) açıkça onayladıktan sonra çağır. Gerekli ayarlar: email, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["invoiceUuid"] = new() { Type = "string", Format = "uuid", Description = "İptal edilecek e-arşiv faturanın ETTN'si (UUID)." }
                },
                Required = ["invoiceUuid"]
            }
        };

    private static OpenAiTool BuildTrendyolEFaturamReSendEInvoiceTool()
        => new()
        {
            Type = "function",
            Name = TrendyolEFaturamReSendEInvoiceTool,
            Description = "Trendyol E-Faturam'da giden bir e-faturayı yeniden gönderir; alıcı etiketi yanlışsa newTargetAlias ile doğru etiket verilir (trendyolefaturam_get_taxpayers ile bulunur). Bu bir yazma işlemidir: yalnızca kullanıcı açıkça onayladıktan sonra çağır. Gerekli ayarlar: email, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["invoiceUuid"] = new() { Type = "string", Format = "uuid", Description = "Yeniden gönderilecek e-faturanın ETTN'si (UUID)." },
                    ["newTargetAlias"] = new() { Type = "string", Description = "Yeni alıcı etiketi, örn. urn:mail:defaultpk@firma.com.tr (opsiyonel)." }
                },
                Required = ["invoiceUuid"]
            }
        };

    private const string TrendyolEFaturamStatusLegend =
        "status kodları: 10 PROCESSING, 20 PROCESSING_DOCUMENT, 29 DOCUMENT_ERROR, 30 CREATED, 40 SENT_TO_GIB, 50 WAITING_FOR_REPLY, 100 DENYING, 105 DENIED, 200 CONFIRMING, 205 CONFIRMED, 305 CANCELLED, 405 FAILED.";

    private static OpenAiTool BuildTrendyolEFaturamInvoiceQueryTool(string toolName, string description)
        => new()
        {
            Type = "function",
            Name = toolName,
            Description = description + " Gerekli ayarlar: email, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["invoiceUuid"] = new() { Type = "string", Format = "uuid", Description = "Faturanın ETTN'si (UUID)." }
                },
                Required = ["invoiceUuid"]
            }
        };
}
