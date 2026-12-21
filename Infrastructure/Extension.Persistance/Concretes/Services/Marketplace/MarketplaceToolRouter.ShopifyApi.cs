using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.Mcp;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Shopify'ın bütün yönetim işlemleri (Admin GraphQL): model işlemi listeden bulur, şemasına bakar, sorguyu kendisi
/// yazar (İkas MCP'nin karşılığı, <c>MarketplaceToolRouter.IkasMcp.cs</c>). Sık sorulanlar için hazır araçlar
/// (<c>MarketplaceToolRouter.ShopifyExtra.cs</c>) önceliklidir. Değişiklik, kullanıcı özeti görüp onaylamadan çalışmaz.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string ShopifyGetApiOperationsTool = "shopify_get_api_operations";
    private const string ShopifyGetApiSchemaTool = "shopify_get_api_schema";
    private const string ShopifyGetApiDataTool = "shopify_get_api_data";
    private const string ShopifyRunApiChangeTool = "shopify_run_api_change";

    private const string ShopifyApiVariablesDescription =
        "Değişkenler, JSON metni, ör. {\"id\":\"gid://shopify/Order/123\"}. Tarihleri ISO biçiminde yaz (2026-12-01T00:00:00+03:00).";

    // Aramasız listede yalnız adlar döner: Shopify'da 700'ü aşkın işlem var, açıklamalarıyla sınırı aşar.
    private const int ShopifyMaxDescribedOperations = 80;

    private sealed record ShopifyApiOperationsArgs(string? Search = null);

    private ProviderToolSet CreateShopifyApiToolSet() =>
        new("shopify",
        [
            BuildTool(ShopifyGetApiOperationsTool,
                "Hazır Shopify araçlarının yapamadığı işler için Shopify'ın bütün yönetim işlemlerini listeler: koleksiyonlar, indirimler ve "
                + "kampanyalar, taslak siparişler, iadeler, iptal, müşteri düzenleme, ürün açma / düzenleme, meta alanlar, sayfalar, blog, "
                + "pazarlar, satış kanalları… Kullanıcının istediğini hazır araç yapmıyorsa desteklenmiyor deme, önce bunu search ile çağır "
                + "(ör. search: discount); hazır araç yetiyorsa onu kullan. Listede olmayan işlem sohbetten yapılamaz.",
                ShopifyCredentialHint,
                new()
                {
                    ["search"] = new()
                    {
                        Type = "string",
                        Description = "İşlem adında ya da açıklamasında geçen İngilizce kelime(ler), ör. discount, refund, collection, metafield. "
                            + "Boş bırakılırsa yalnız adlar döner."
                    }
                }),
            BuildTool(ShopifyGetApiSchemaTool,
                "Shopify işleminin GraphQL şemasını (argümanlar, dönen alanlar, zorunlu girdiler) getirir. Sorgu ya da değişiklik yazmadan önce "
                + "çağır; alan adı uydurma.",
                ShopifyCredentialHint,
                new()
                {
                    ["operationName"] = new() { Type = "string", Description = $"{ShopifyGetApiOperationsTool} listesindeki ad, ör. discountNodes (zorunlu)." },
                    ["typeNames"] = new()
                    {
                        Type = "array",
                        Items = new() { Type = "string" },
                        Description = "Şemada alanları yazmayan tiplerin adları (en çok 15); yalnız onlar döner. İlk çağrıda boş bırak."
                    }
                },
                ["operationName"]),
            BuildTool(ShopifyGetApiDataTool,
                "Shopify'da kendi yazdığın GraphQL sorgusunu çalıştırır; yalnız okur. Yalnız gereken alanları iste; listede first ver (en çok 50) "
                + "ve sayfalamak için pageInfo { hasNextPage endCursor } iste. Sipariş toplamı ya da en çok satanlar için "
                + $"{ShopifyGetSalesSummaryTool}, sipariş listesi için {ShopifyGetOrderListTool} daha uygundur. Kullanıcı liste istediyse columns "
                + "ver: kayıtlar ekranda o Türkçe başlıklarla tablo olur; kolonlara teknik ID koyma. Toplam hesaplayacaksan bütün sayfaları oku, "
                + "okuyamadıysan eksik olduğunu söyle.",
                ShopifyCredentialHint,
                new()
                {
                    ["query"] = new()
                    {
                        Type = "string",
                        Description = "Tek sorgu (zorunlu), ör. query { collections(first: 20) { nodes { title productsCount { count } } } }."
                    },
                    ["variables"] = new() { Type = "string", Description = ShopifyApiVariablesDescription },
                    ["columns"] = new()
                    {
                        Type = "array",
                        Description = "Ekrandaki tablonun kolonları; kullanıcı liste istemediyse boş.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new()
                            {
                                ["title"] = new() { Type = "string", Description = "Türkçe başlık, ör. Koleksiyon." },
                                ["path"] = new() { Type = "string", Description = "Kaydın içindeki alanın yolu, ör. title ya da productsCount.count." }
                            },
                            Required = ["title", "path"]
                        }
                    }
                },
                ["query"]),
            BuildTool(ShopifyRunApiChangeTool,
                "Shopify mağazasında kayıt değiştirir: kendi yazdığın GraphQL mutation'ı çalıştırır (ürün, koleksiyon, indirim, taslak sipariş, "
                + "iptal, iade, müşteri, meta alan…). Aynı işi yapan hazır araç varsa onu kullan. Bu bir yazma işlemidir ve bazıları geri "
                + $"alınamaz: önce {ShopifyGetApiSchemaTool} ile şemaya, {ShopifyGetApiDataTool} ya da hazır araçlarla değişecek kaydın bugünkü "
                + "hâline bak. Sonucu userErrors ile iste; userErrors doluysa değişiklik yapılmamıştır, kullanıcıya söyle. " + ApprovalFlowRule,
                ShopifyCredentialHint,
                new()
                {
                    ["query"] = new()
                    {
                        Type = "string",
                        Description = "Tek mutation, ör. mutation { tagsAdd(id: \"gid://shopify/Order/1\", tags: [\"VIP\"]) { userErrors { field message } } }. "
                            + "changeId verilince boş."
                    },
                    ["variables"] = new() { Type = "string", Description = $"{ShopifyApiVariablesDescription} changeId verilince boş." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                })
        ],
        ExecuteShopifyApiToolAsync);

    private async Task<MarketplaceToolResult> ExecuteShopifyApiToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        try
        {
            return toolName.ToLowerInvariant() switch
            {
                ShopifyGetApiOperationsTool => ToHiddenShopifyResult(toolName, await GetShopifyOperationListAsync(companyId, payload, cancellationToken)),
                ShopifyGetApiSchemaTool => ToHiddenShopifyResult(toolName, await GetShopifySchemaAsync(companyId, payload, cancellationToken)),
                ShopifyGetApiDataTool => await GetShopifyApiDataAsync(companyId, payload, cancellationToken),
                ShopifyRunApiChangeTool => ToShopifyChangeResult(await _shopifyAdminApiService.ExecuteChangeAsync(
                    companyId, DeserializeOrDefault<ShopifyAdminApiRequest>(payload) ?? new ShopifyAdminApiRequest(), cancellationToken)),
                _ => MarketplaceToolResult.Fail("shopify", toolName, "Desteklenmeyen Shopify tool'u.")
            };
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return MarketplaceToolResult.Fail("shopify", toolName, ex.Message);
        }
    }

    private async Task<object> GetShopifyOperationListAsync(Guid companyId, string payload, CancellationToken cancellationToken)
    {
        var operations = await _shopifyAdminApiService.GetOperationsAsync(companyId, cancellationToken);
        var words = (DeserializeOrDefault<ShopifyApiOperationsArgs>(payload)?.Search ?? string.Empty)
            .Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (words.Length == 0)
        {
            return new
            {
                note = "Yalnız adlar; açıklamalar için search ile yeniden çağır.",
                read = operations.Where(operation => operation.Type == "query").Select(operation => operation.Name).ToList(),
                change = operations.Where(operation => operation.Type != "query").Select(operation => operation.Name).ToList()
            };
        }

        bool Matches(ShopifyAdminApiOperation operation)
            => words.Any(word => operation.Name.Contains(word, StringComparison.OrdinalIgnoreCase)
                || (operation.Description?.Contains(word, StringComparison.OrdinalIgnoreCase) ?? false));

        // Adında geçen, açıklamasında geçenden önce gelir.
        var matches = operations.Where(Matches)
            .OrderByDescending(operation => words.Any(word => operation.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        static List<string> Describe(IEnumerable<ShopifyAdminApiOperation> source)
            => source.Select(operation => operation.Description is null ? operation.Name : $"{operation.Name}: {operation.Description}").ToList();

        return new
        {
            note = matches.Count > ShopifyMaxDescribedOperations
                ? $"{matches.Count} işlem bulundu, ilk {ShopifyMaxDescribedOperations} gösteriliyor; daha dar bir kelimeyle ara."
                : matches.Count == 0 ? "Bulunamadı; başka bir İngilizce kelimeyle ara ya da search'ü boş bırakıp adlara bak." : null,
            read = Describe(matches.Take(ShopifyMaxDescribedOperations).Where(operation => operation.Type == "query")),
            change = Describe(matches.Take(ShopifyMaxDescribedOperations).Where(operation => operation.Type != "query"))
        };
    }

    private Task<string> GetShopifySchemaAsync(Guid companyId, string payload, CancellationToken cancellationToken)
    {
        var args = DeserializeOrDefault<IkasMcpSchemaArgs>(payload) ?? new IkasMcpSchemaArgs();
        return _shopifyAdminApiService.GetSchemaAsync(companyId, args.OperationName ?? string.Empty, args.TypeNames, cancellationToken);
    }

    private async Task<MarketplaceToolResult> GetShopifyApiDataAsync(Guid companyId, string payload, CancellationToken cancellationToken)
    {
        var request = DeserializeOrDefault<ShopifyAdminApiRequest>(payload) ?? new ShopifyAdminApiRequest();
        var data = await _shopifyAdminApiService.QueryAsync(companyId, request, cancellationToken);

        if (IkasMcpTableBuilder.Build(data, DeserializeOrDefault<IkasMcpColumnsArgs>(payload)?.Columns) is not { } table)
            return ToHiddenShopifyResult(ShopifyGetApiDataTool, data);

        return MarketplaceToolResult.Ok("shopify", ShopifyGetApiDataTool, JsonSerializer.Serialize(table.Rows), table.Rows.Count) with
        {
            ModelResultJson = BuildShopifyModelResult(data, "Kayıtlar cevabın altında tablo olarak gösteriliyor (ilk 10 satır); satırları metinde yeniden yazma.")
        };
    }

    /// <summary>Ekranda tablo çizilmeyen sonuç: cevabı model yazar.</summary>
    private static MarketplaceToolResult ToHiddenShopifyResult(string toolName, object result)
        => MarketplaceToolResult.Ok("shopify", toolName, "{}") with
        {
            IsShownOnScreen = false,
            ModelResultJson = BuildShopifyModelResult(result, note: null)
        };

    /// <summary>Değişikliğin sonucu. Mağaza değişmiş olabilir: yanıtı uzun olsa da hata dönmez, yoksa yapılan iş yapılmamış sanılır.</summary>
    private static MarketplaceToolResult ToShopifyChangeResult(JsonElement data)
        => data.GetRawText().Length <= IkasMcpMaxResultLength / 2
            ? ToHiddenShopifyResult(ShopifyRunApiChangeTool, data)
            : ToHiddenShopifyResult(ShopifyRunApiChangeTool, "Değişiklik gönderildi; Shopify'ın yanıtı uzun olduğu için gösterilmiyor.");

    private static string BuildShopifyModelResult(object result, string? note)
    {
        var json = JsonSerializer.Serialize(new { success = true, note, result }, IkasMcpResultJsonOptions);
        return json.Length <= IkasMcpMaxResultLength
            ? json
            : throw AppErrors.ShopifyInvalidRequest(
                $"Sonuç çok uzun ({json.Length} karakter, en fazla {IkasMcpMaxResultLength}); daha az alan iste ya da listedeki kayıt sayısını (first) düşür.");
    }
}
