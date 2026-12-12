using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// ERP sorgusunu bütün sayfalarıyla okur. Sorgular sayfa başına en fazla <see cref="PageSize"/> kayıt döndürür ve
/// toplamı bildirir; sayfa parametresi olmayan sorgu tek seferde okunur.
/// </summary>
internal static class ErpListReader
{
    private const string Title = "ERP Listesi";
    private const string PageParameter = "Page";
    private const string PageSizeParameter = "PageSize";
    private const int PageSize = 100;
    private const int MaxRecords = 10_000;

    internal static async Task<MarketplaceListResult> ReadAllAsync(
        INebimToolRouter router,
        Guid companyId,
        OpenAiTool tool,
        IReadOnlyList<string> argumentsList,
        CancellationToken cancellationToken)
    {
        var records = new List<JsonElement>();
        var pageName = FindParameter(tool, PageParameter);
        var pageSizeName = FindParameter(tool, PageSizeParameter);

        foreach (var argumentsJson in argumentsList)
        {
            var arguments = JsonNode.Parse(argumentsJson) as JsonObject ?? [];
            if (pageSizeName is not null)
                arguments[pageSizeName] = PageSize;

            var readCount = 0;
            for (var page = 1; ; page++)
            {
                if (pageName is not null)
                    arguments[pageName] = page;

                var result = await router.ExecuteToolAsync(companyId, tool.Name, arguments.ToJsonString(), cancellationToken);
                if (!result.Success)
                    return Complete(records, isTruncated: true, result.Error ?? "ERP sorgusu çalıştırılamadı.");

                var pageRecords = ReadRecords(result);
                records.AddRange(pageRecords.Take(MaxRecords - records.Count));
                readCount += pageRecords.Count;

                var hasNextPage = pageName is not null && pageRecords.Count > 0 && readCount < result.TotalCount;
                if (records.Count == MaxRecords)
                    return Complete(records, isTruncated: hasNextPage || argumentsJson != argumentsList[^1]);

                if (!hasNextPage)
                    break;
            }
        }

        return Complete(records, isTruncated: false);
    }

    /// <summary>Okunmuş kayıt varsa hata yerine eksik liste döner.</summary>
    private static MarketplaceListResult Complete(List<JsonElement> records, bool isTruncated, string? errorMessage = null)
        => new(Title, MarketplaceListKind.Other, records, isTruncated, records.Count == 0 ? errorMessage : null);

    private static List<JsonElement> ReadRecords(NebimToolExecutionResponse result)
    {
        using var document = JsonDocument.Parse(result.ResponseJson);
        var root = document.RootElement;

        return root.ValueKind switch
        {
            JsonValueKind.Array => [.. root.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).Select(item => item.Clone())],
            JsonValueKind.Object => [root.Clone()],
            _ => []
        };
    }

    /// <summary>Parametre adı sorguda tanımlandığı yazımla gönderilir.</summary>
    private static string? FindParameter(OpenAiTool tool, string name)
        => tool.Parameters?.Properties?.Keys.FirstOrDefault(key => key.Equals(name, StringComparison.OrdinalIgnoreCase));
}
