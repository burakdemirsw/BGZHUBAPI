using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices;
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
    IAiReportService reportService,
    INebimCustomQueryService customQueryService,
    ILogger<AiReportChatTool> logger) : IAiReportChatTool
{
    internal const string ToolName = "create_report";

    private const string LateOrderHint = "Geciken sipariş (kargoya verilmemiş, süresi geçmiş) için \"" + OrderShippingDeadline.DelayHeader + "\" gt 0 ile süz, dönemi last_30_days seç ve "
        + "listenin status süzgeci varsa kargoya verilmemiş her durum için ayrı kaynak yaz (ör. Created, Picking, Invoiced); gecikme Trendyol, Hepsiburada, n11 ve Boyner'de vardır. ";

    private const string LinkHint = "Bir listede olup ötekinde olmayanlar (ör. Trendyol'da olup Ticimax'e akmayan sipariş) ya da iki listeyi yan yana koymak için "
        + "kaynaklara key ver ve links yaz (keep unmatched / matched / all); links'te anılan kaynak tabloya eklenmez, ana tabloyu süzer ya da ona kolon ekler. "
        + "Önceki kaynağın her değeriyle başka bir okuma aracını çağırman gerekiyorsa (ör. her sipariş numarasıyla sipariş arama) o kaynağa forEach yaz; "
        + "sonucunda aranan değer \"" + AiReportForEach.ValueHeader + "\" kolonundadır, links'te sourceColumn olarak onu kullan. forEach değer başına istek atar, liste aracı varsa onu seç. "
        + "İki kolonu karşılaştırmak için süzgece valueColumn yaz. ";

    private const string ShortcutHint = "Kullanıcı bir cevabı ya da aramayı kısayol olarak kaydetmek isterse (\"bunu /trendyolkontrol olarak kaydet\") shortcut ile çağır: "
        + "o cevapta çağırdığın araçları aynı sırayla kaynak yaz, tarihleri period yap, sonuca nasıl vardığını links / filters ile kur ve emptyMessage / resultMessage yaz. "
        + "Kısayol sonra AI çalışmadan bu tarifle çalışır; tarifte olmayan bir hesap kısayolda da olmaz. "
        + "Kaydedilmemiş ERP sorgusu (" + NebimCustomQueryTools.RunOnce + ") kısayolda kaynak olamaz: önce " + NebimCustomQueryTools.Save
        + " ile kaydet, kaynağa " + NebimCustomQueryTools.Run + " yaz. ";

    /// <summary>
    /// Sohbetin sabit talimatı: "bunu /ad olarak kaydet" isteği. Araç katalogdayken model tanımındaki ipucunu görmez; talimat
    /// olmadan isteği hafızaya ya da özel sorguya yazıyor, "kaydedemem" diyordu.
    /// </summary>
    internal const string ShortcutInstruction = "KISAYOL: Kullanıcı bir cevabı ya da aramayı \"/ad\" ile kaydetmeni isterse (ör. \"bunu /trendyolkontrol olarak kaydet\") "
        + ToolName + "'u (katalogdaysa önce " + AiChatToolCatalog.ToolName + " ile yükleyip) shortcut = ad vererek çağır; kaynakları o cevapta çağırdığın araçlardan kur. "
        + "Kısayol hafıza kaydı ya da özel sorgu değildir: hafızaya yazma, yalnız sorguyu kaydedip bırakma, \"kaydedemem\" deme. "
        + "Cevap kaydedilmemiş ERP sorgusundan (" + NebimCustomQueryTools.RunOnce + ") geldiyse önce " + NebimCustomQueryTools.Save + " ile aynı adla kaydet, sonra kısayolda kaynak olarak "
        + NebimCustomQueryTools.Run + " yaz; cevap kayıtlı sorgudan geldiyse doğrudan onu kaynak yap.";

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
    public async Task<NebimToolExecutionResponse> ExecuteAsync(AiReportChatContext context, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var companyId = context.CompanyId;
        try
        {
            var request = AiReportDefinitionReader.Read(argumentsJson);
            // AI'ın yazdığı sorgu kısayolda saklanırsa Özel Sorgular ekranında görünmez, oradan kapatılamaz.
            if (request.Shortcut is not null && request.Definition.Sources.Any(source => NebimCustomQueryTools.IsRunOnce(source.ToolName)))
                return AiReportChatResponse.Failure(ToolName, $"Kaydedilmemiş sorgu ({NebimCustomQueryTools.RunOnce}) kısayolda kaynak olamaz. Önce {NebimCustomQueryTools.Save} ile "
                    + $"kaydet, sonra kaynak olarak {NebimCustomQueryTools.Run} yazıp (Name = kaydettiğin ad) yeniden çağır.");

            await EnsureQueriesOpenAsync(companyId, request.Definition, cancellationToken);
            var definition = await ResolvePeriodAsync(companyId, request.Definition, cancellationToken);
            var run = await reportRunner.RunAsync(companyId, definition, new AiReportRunOptions(IsStrict: true), cancellationToken);

            if (request.Shortcut is not { } command)
                return AiReportChatResponse.Success(ToolName, new AiChatReport(request.Title, definition), run);

            // Tarif önce çalıştırıldı: kısayol yalnız sonucu hesaplanabilen tarifle kaydedilir.
            if (context.UserId is not { } userId)
                return AiReportChatResponse.Failure(ToolName, "Kısayolu kaydedecek kullanıcı bilinmiyor; rapor kısayolsuz gösterilebilir.");

            var saved = await reportService.SaveShortcutAsync(userId, context.ConversationId, command, request.Title, definition, cancellationToken);
            return AiReportChatResponse.Success(ToolName, new AiChatReport(request.Title, definition, saved.ReportId), run, ShortcutNote(command, saved.IsUpdated));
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

    private static string ShortcutNote(string command, bool isUpdated)
        => $"Rapor /{command} kısayoluyla kaydedildi{(isUpdated ? " (aynı adlı eski kısayolun yerine)" : string.Empty)}. Kullanıcıya söyle: sohbete /{command} "
            + "yazınca aynı adımlar AI çalışmadan, kredi harcamadan çalışır; rapor Özel Raporlar'da da durur. Ekrandaki sonucun önceki cevabınla aynı olup "
            + "olmadığına bakmasını iste; değilse tarifi düzeltip aynı shortcut ile yeniden kaydet.";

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
        // İlk cümle araç kataloğundaki özettir (AiChatToolCatalog.Summarize): model aracı yalnız ona bakarak yükler.
        var description = "Özel rapor hazırlar ya da bir cevabı \"/ad\" kısayolu olarak kaydeder (AI'sız, kredisiz çalışır). "
            + "Bir ya da birkaç liste aracının bütün kayıtlarını okur, süzer, gruplar, toplar ve tablo olarak ekranda gösterir. "
            + "Kullanıcı rapor, döküm, özet tablo, \"en çok / en az\", \"X'e göre dağılım\", günlük / haftalık / aylık karşılaştırma istediğinde kullan; toplamı önizleme satırlarından kendin hesaplama. "
            + "Kaynak olarak bu konuşmada sana sunulan listeleme araçları kullanılabilir"
            + (otherSources.Count > 0 ? $"; ayrıca şirketin diğer eklentilerinden: {string.Join(", ", otherSources)}. " : ". ")
            + "Birden çok kaynak tek tabloda birleşir, \"Kaynak\" kolonu listenin adını taşır. "
            + $"Sipariş listesi kolonları: {Headers(MarketplaceListKind.Orders)} (her ürün ayrı satırdır; sipariş sayısı için count_distinct Sipariş No). "
            + $"İade: {Headers(MarketplaceListKind.Claims)}. Ürün / stok: {Headers(MarketplaceListKind.Products)}. "
            + $"Müşteri sorusu: {Headers(MarketplaceListKind.Questions)}. "
            + LateOrderHint
            + LinkHint
            + ShortcutHint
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
                    ["sources"] = List("Okunacak listeler, çalışma sırasıyla.", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["toolName"] = Text("Listeleme aracının adı, ör. trendyol_get_orders; forEach'te tek kayıt arayan okuma aracı da olur."),
                        ["arguments"] = Text("Aracın süzgeç argümanları, JSON metni. Sayfa ve (period verildiyse) tarih yazılmaz. Boş olabilir."),
                        ["key"] = Text("Kaynağın kısa adı, ör. Ticimax; links ve forEach bu adla anar."),
                        ["forEach"] = new()
                        {
                            Type = "object",
                            Description = "Aracı önceki kaynağın kolonundaki her değerle ayrı çağırır.",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["source"] = Text("Değerlerin okunacağı önceki kaynağın key'i."),
                                ["column"] = Text("Değerlerin kolonu."),
                                ["argument"] = Text("Değerin yazılacağı argüman, ör. orderNumber.")
                            },
                            Required = ["source", "column", "argument"]
                        }
                    }, ["toolName"]),
                    ["period"] = Choice("Göreli dönem; rapor kaydedilince her çalıştığında güncel tarihe göre hesaplanır. Kullanıcı belirli tarih verdiyse boş bırak, tarihi arguments'a yaz.", AiReportPeriods.Codes),
                    ["links"] = List("Ana tabloyu başka bir kaynağın kayıtlarıyla eşleştirir; sırayla, süzgeçlerden önce uygulanır.", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["source"] = Text("Eşleşecek kaynağın key'i."),
                        ["column"] = Text("Ana tablodaki kolon, ör. Sipariş No."),
                        ["sourceColumn"] = Text("Kaynaktaki kolon; boşsa column ile aynı."),
                        ["keep"] = Choice("unmatched: karşılığı olmayan satırlar, matched: olanlar, all: hepsi.", AiReportLinkKeeps.Values),
                        ["columns"] = new() { Type = "array", Description = "Eşleşen kayıttan eklenecek kolonlar (\"{key} {kolon}\" adıyla).", Items = new OpenAiPropertyDefinition { Type = "string" } }
                    }, ["source", "column", "keep"]),
                    ["filters"] = List("Satır süzgeçleri (hepsi birden uygulanır).", new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        ["column"] = Text("Kolon başlığı."),
                        ["operator"] = Choice("İşlem.", AiReportOperators.All),
                        ["value"] = Text("Değer; sayıda ondalık nokta, tarihte yyyy-MM-dd. empty / not_empty için boş."),
                        ["valueColumn"] = Text("Sabit değer yerine aynı satırın bu kolonuyla karşılaştır.")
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
                    ["limit"] = new() { Type = "integer", Description = "En fazla satır, ör. ilk 20 için 20. Boşsa hepsi." },
                    ["shortcut"] = Text("Yalnız kullanıcı kısayol olarak kaydetmek isterse: başında / olmadan ad, ör. trendyolticimaxkontrol."),
                    ["emptyMessage"] = Text("Kısayolda sonuç boşken yazılacak cümle, ör. Ticimax'e akmayan sipariş yok."),
                    ["resultMessage"] = Text("Kısayolda sonuç doluyken yazılacak cümle; {adet} satır sayısıdır, ör. {adet} sipariş Ticimax'e akmamış.")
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
