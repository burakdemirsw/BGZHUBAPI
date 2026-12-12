using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiReportChatTool(
    IAiChatListReader listReader,
    IAiReportRunner reportRunner,
    INebimCustomQueryService customQueryService,
    ILogger<AiReportChatTool> logger) : IAiReportChatTool
{
    internal const string ToolName = "create_report";

    private const string LateOrderHint = "Geciken sipariş (kargoya verilmemiş, süresi geçmiş) için \"" + OrderShippingDeadline.DelayHeader + "\" gt 0 ile süz, dönemi last_30_days seç ve "
        + "listenin status süzgeci varsa kargoya verilmemiş her durum için ayrı kaynak yaz (ör. Created, Picking, Invoiced); gecikme Trendyol, Hepsiburada, n11 ve Boyner'de vardır. ";

    private const string ErpHint = "ERP verisinde toplamı ve sıralamayı sorgu yapabiliyorsa önce sorguyu kullan (sonucu ekranda kaydedilebilir); bu aracı hazır sorgunun "
        + "sonucunu gruplamak ya da ERP ile pazaryerini birleştirmek için kullan. ERP sorgularının kolonları sorguya göre değişir; bilmiyorsan kolonsuz dene, hata mesajı kolonları yazar. ";

    /// <inheritdoc />
    public bool IsReportTool(string toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public async Task<OpenAiTool?> GetToolAsync(Guid companyId, IReadOnlyList<OpenAiTool> offeredTools, bool isErp, CancellationToken cancellationToken = default)
    {
        var listTools = await listReader.GetMarketplaceToolsAsync(companyId, cancellationToken);
        var offeredNames = offeredTools.Select(tool => tool.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var hasErpSource = isErp && offeredTools.Any(tool => !NebimCustomQueryTools.IsPreparation(tool.Name)
            && ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Read);
        if (listTools.Count == 0 && !hasErpSource)
            return null;

        // Bu turda sunulmayan listeler (şirketin diğer eklentileri) adlarıyla bildirilir.
        var otherSources = listTools.Select(tool => tool.Name).Where(name => !offeredNames.Contains(name)).ToList();
        return BuildTool(otherSources, isErp);
    }

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken = default)
    {
        try
        {
            var (title, requested) = AiReportDefinitionReader.Read(argumentsJson);
            await EnsureQueriesOpenAsync(companyId, requested, cancellationToken);
            var definition = await ResolvePeriodAsync(companyId, requested, cancellationToken);
            var run = await reportRunner.RunAsync(companyId, definition, new AiReportRunOptions(IsStrict: true), cancellationToken);

            return AiReportChatResponse.Success(ToolName, new AiChatReport(title, definition), run);
        }
        catch (Exception ex) when (ex is ReportDefinitionException or AppException)
        {
            return AiReportChatResponse.Failure(ToolName, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Beklenmeyen hata sohbet turunu düşürmez; ayrıntı modele verilmez.
            logger.LogError(ex, "Özel rapor hazırlanamadı. CompanyId={CompanyId}", companyId);
            return AiReportChatResponse.Failure(ToolName, "Rapor şu an hazırlanamadı.");
        }
    }

    /// <summary>Özel Sorgular ekranından kapatılan sorgu yeni rapora kaynak olamaz; önceden kaydedilmiş raporlar etkilenmez.</summary>
    private async Task EnsureQueriesOpenAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken)
    {
        foreach (var source in definition.Sources.Where(source => NebimCustomQueryTools.IsRun(source.ToolName)))
        {
            foreach (var arguments in source.Arguments)
            {
                if (await customQueryService.IsClosedAsync(companyId, arguments, cancellationToken))
                    throw new ReportDefinitionException("Bu sorgu Özel Sorgular ekranından kapatılmış, raporda kullanma. Başka bir kaynak seç.");
            }
        }
    }

    /// <summary>Tarih almayan listede (stok, ürün) dönem yok sayılır; tarih alan listede dönem ya da tarih zorunludur.</summary>
    private async Task<AiReportDefinition> ResolvePeriodAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken)
    {
        if (!await reportRunner.SupportsPeriodAsync(companyId, definition, cancellationToken))
            return definition with { Period = null };

        if (definition.Period is null && await reportRunner.GetFixedRangeAsync(companyId, definition, cancellationToken) is null)
            throw new ReportDefinitionException($"Bu liste tarihle okunur: period verin ({string.Join(", ", AiReportPeriods.Codes)}) ya da başlangıç ve bitiş tarihini arguments içinde yazın.");

        return definition;
    }

    private static OpenAiTool BuildTool(List<string> otherSources, bool isErp)
    {
        var description = "Özel rapor hazırlar: bir ya da birkaç liste aracının bütün kayıtlarını okur, süzer, gruplar, toplar ve tablo olarak ekranda gösterir. "
            + "Kullanıcı rapor, döküm, özet tablo, \"en çok / en az\", \"X'e göre dağılım\", günlük / haftalık / aylık karşılaştırma istediğinde kullan; toplamı önizleme satırlarından kendin hesaplama. "
            + "Kaynak olarak bu konuşmada sana sunulan listeleme araçları kullanılabilir"
            + (otherSources.Count > 0 ? $"; ayrıca şirketin diğer eklentilerinden: {string.Join(", ", otherSources)}. " : ". ")
            + "Birden çok kaynak tek tabloda birleşir, \"Kaynak\" kolonu listenin adını taşır. "
            + $"Sipariş listesi kolonları: {Headers(MarketplaceListKind.Orders)} (her ürün ayrı satırdır; sipariş sayısı için count_distinct Sipariş No). "
            + $"İade: {Headers(MarketplaceListKind.Claims)}. Ürün / stok: {Headers(MarketplaceListKind.Products)}. "
            + $"Müşteri sorusu: {Headers(MarketplaceListKind.Questions)}. "
            + LateOrderHint
            + (isErp ? ErpHint : string.Empty)
            + "Satış raporunda iptal ve iadeleri yalnız kullanıcı isterse süz; sonuçtaki durum dağılımını söyle.";

        return new OpenAiTool
        {
            Name = ToolName,
            Description = description,
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["title"] = Text("Raporun kısa Türkçe adı, ör. Pazaryerine göre satış."),
                    ["sources"] = List("Okunacak listeler.", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["toolName"] = Text("Listeleme aracının adı, ör. trendyol_get_orders."),
                        ["arguments"] = Text("Aracın süzgeç argümanları, JSON metni. Sayfa ve (period verildiyse) tarih yazılmaz. Boş olabilir.")
                    }, ["toolName"]),
                    ["period"] = Choice("Göreli dönem; rapor kaydedilince her çalıştığında güncel tarihe göre hesaplanır. Kullanıcı belirli tarih verdiyse boş bırak, tarihi arguments'a yaz.", AiReportPeriods.Codes),
                    ["filters"] = List("Satır süzgeçleri (hepsi birden uygulanır).", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["column"] = Text("Kolon başlığı."),
                        ["operator"] = Choice("İşlem.", AiReportOperators.All),
                        ["value"] = Text("Değer; sayıda ondalık nokta, tarihte yyyy-MM-dd. empty / not_empty için boş.")
                    }, ["column", "operator"]),
                    ["groupBy"] = List("Gruplama kolonları; düz liste için boş.", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["column"] = Text("Kolon başlığı."),
                        ["dateUnit"] = Choice("Yalnız tarih kolonunda.", AiReportDateUnits.All)
                    }, ["column"]),
                    ["measures"] = List("Hesaplanan kolonlar.", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["function"] = Choice("Hesap.", AiReportFunctions.All),
                        ["column"] = Text("Kolon başlığı; count için boş."),
                        ["title"] = Text("Sonuç kolonunun Türkçe başlığı, ör. Satış Adedi.")
                    }, ["function"]),
                    ["columns"] = new()
                    {
                        Type = "array", Description = "Düz listede gösterilecek kolonlar; boşsa hepsi.", Items = new OpenAiPropertyDefinition { Type = "string" }
                    },
                    ["sortBy"] = Text("Sıralanacak sonuç kolonunun başlığı; boşsa ilk ölçüye göre büyükten küçüğe."),
                    ["sortDescending"] = new() { Type = "boolean", Description = "Büyükten küçüğe." },
                    ["limit"] = new() { Type = "integer", Description = "En fazla satır, ör. ilk 20 için 20. Boşsa hepsi." }
                },
                Required = ["title", "sources"]
            }
        };
    }

    private static string Headers(MarketplaceListKind kind) => string.Join(", ", ExportLayout.Find(kind)!.Columns.Select(column => column.Header));

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };

    private static OpenAiPropertyDefinition Choice(string description, IReadOnlyList<string> values)
        => new() { Type = "string", Description = description, Enum = [.. values] };

    private static OpenAiPropertyDefinition List(string description, Dictionary<string, OpenAiPropertyDefinition> properties, List<string> required)
        => new() { Type = "array", Description = description, Items = new OpenAiPropertyDefinition { Type = "object", Properties = properties, Required = required } };
}
