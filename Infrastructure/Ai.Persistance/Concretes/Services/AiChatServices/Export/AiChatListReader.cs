using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <inheritdoc />
public sealed class AiChatListReader(
    IAiChatContextService contextService,
    IMarketplaceToolRouter marketplaceToolRouter,
    IMarketplaceListReader marketplaceListReader,
    INebimToolRouter nebimToolRouter,
    IExtensionToolPermissionService toolPermissionService) : IAiChatListReader
{
    private const int MaxLookupTitleLength = 60;

    /// <summary>Şirketin eklentisindeki araç ve şirketin ona izni.</summary>
    private sealed record MarketplaceTool(OpenAiTool Tool, bool IsAllowed);

    /// <inheritdoc />
    public async Task<OpenAiTool> GetToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken = default)
    {
        if (marketplaceListReader.CanRead(toolName))
            return await GetMarketplaceToolAsync(companyId, toolName, cancellationToken);

        return await FindMarketplaceToolAsync(companyId, toolName, cancellationToken) is { } lookup
            ? EnsureLookup(lookup)
            : await GetErpToolAsync(companyId, toolName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<OpenAiTool>> GetMarketplaceToolsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var tools = new List<OpenAiTool>();
        foreach (var extension in await contextService.GetActiveExtensionsAsync(companyId, cancellationToken))
        {
            var listTools = MarketplaceExtensionTools.Resolve(marketplaceToolRouter, extension)
                .Where(tool => marketplaceListReader.CanRead(tool.Name))
                .ToList();
            if (listTools.Count == 0)
                continue;

            var access = await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
            tools.AddRange(listTools.Where(tool => access.AllowedToolNames.Contains(tool.Name)));
        }

        return tools;
    }

    /// <inheritdoc />
    public async Task<MarketplaceListResult> ReadAsync(
        Guid companyId,
        string toolName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default)
    {
        if (marketplaceListReader.CanRead(toolName))
        {
            var listTool = await GetMarketplaceToolAsync(companyId, toolName, cancellationToken);
            return await marketplaceListReader.ReadAllAsync(companyId, listTool.Name, arguments, cancellationToken);
        }

        if (await FindMarketplaceToolAsync(companyId, toolName, cancellationToken) is { } lookup)
            return await ReadLookupAsync(companyId, EnsureLookup(lookup), arguments, cancellationToken);

        var erpTool = await GetErpToolAsync(companyId, toolName, cancellationToken);
        return await ErpListReader.ReadAllAsync(nebimToolRouter, companyId, erpTool, arguments, cancellationToken);
    }

    private async Task<OpenAiTool> GetMarketplaceToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
        => await FindMarketplaceToolAsync(companyId, toolName, cancellationToken) is { IsAllowed: true } found
            ? found.Tool
            : throw AppErrors.AiChatExportToolUnavailable;

    /// <summary>Şirketin açık eklentilerinde aracı arar; eklenti kapatılmış ya da araç kaldırılmışsa null.</summary>
    private async Task<MarketplaceTool?> FindMarketplaceToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
    {
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        foreach (var extension in extensions)
        {
            var tool = MarketplaceExtensionTools.Resolve(marketplaceToolRouter, extension)
                .FirstOrDefault(candidate => candidate.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
            if (tool is null)
                continue;

            var access = await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
            return new MarketplaceTool(tool, access.AllowedToolNames.Contains(tool.Name));
        }

        return null;
    }

    /// <summary>
    /// Liste olmayan eklenti aracı (ör. sipariş numarasıyla sipariş arama) yalnız okuyorsa ve izinliyse kaynak olur; kayıt
    /// değiştiren araç hiçbir zaman çalıştırılmaz.
    /// </summary>
    private static OpenAiTool EnsureLookup(MarketplaceTool found)
        => found.IsAllowed && AiChatReadOnlyTools.Filter([found.Tool]).Count == 1
            ? found.Tool
            : throw AppErrors.AiChatExportToolUnavailable;

    /// <summary>
    /// Aracı her argüman setiyle bir kez çağırır. Kayıt bulunamadıysa sağlayıcı boş sonuç döner; çağrı hata verirse okuma
    /// durur: hata "kayıt yok" sayılırsa rapor olmayan bir eksiği (ör. "siparişe akmamış") gösterir.
    /// </summary>
    private async Task<MarketplaceListResult> ReadLookupAsync(
        Guid companyId, OpenAiTool tool, IReadOnlyList<string> argumentsList, CancellationToken cancellationToken)
    {
        var title = LookupTitle(tool);
        var records = new List<JsonElement>();
        foreach (var arguments in argumentsList)
        {
            var result = await marketplaceToolRouter.ExecuteToolAsync(companyId, tool.Name, arguments, cancellationToken);
            if (!result.Success)
                return new MarketplaceListResult(title, MarketplaceListKind.Other, [], IsTruncated: false, result.ErrorMessage ?? "Kayıt okunamadı.");

            records.AddRange(ReadLookupRecords(result.DataJson));
        }

        return new MarketplaceListResult(title, MarketplaceListKind.Other, records, IsTruncated: false);
    }

    /// <summary>Tek kayıt nesne, birden çoğu dizi olarak gelir; boş sonuç (null) kayıt yok demektir.</summary>
    private static IEnumerable<JsonElement> ReadLookupRecords(string? dataJson)
    {
        if (string.IsNullOrWhiteSpace(dataJson))
            return [];

        using var document = JsonDocument.Parse(dataJson);
        var root = document.RootElement;
        return root.ValueKind switch
        {
            JsonValueKind.Object => [root.Clone()],
            JsonValueKind.Array => [.. root.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).Select(item => item.Clone())],
            _ => []
        };
    }

    /// <summary>Aracın açıklamasının ilk cümlesi ("Kaynak" kolonunda ve raporun kaynak listesinde görünür).</summary>
    private static string LookupTitle(OpenAiTool tool)
    {
        var description = tool.Description?.Trim() ?? string.Empty;
        var end = description.IndexOfAny(['.', '\n']);
        var sentence = (end > 0 ? description[..end] : description).Trim();
        return sentence.Length == 0 ? tool.Name
            : sentence.Length <= MaxLookupTitleLength ? sentence
            : $"{sentence[..MaxLookupTitleLength].TrimEnd()}…";
    }

    private async Task<OpenAiTool> GetErpToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
    {
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        var erp = extensions.FirstOrDefault(AiChatExtensionLoader.IsErp);

        var tool = erp is null || (await toolPermissionService.GetToolAccessAsync(companyId, erp.ExtensionId, cancellationToken)).IsClosed(toolName)
            ? null
            : (await nebimToolRouter.GetToolsByNamesAsync(companyId, [toolName], cancellationToken)).FirstOrDefault();

        // Sorgu hazırlama araçları (tablo yapısı, sorgu kaydı) okuma tipindedir ama liste değildir.
        return tool is null || NebimCustomQueryTools.IsPreparation(tool.Name) || ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Write
            ? throw AppErrors.AiChatExportToolUnavailable
            : tool;
    }
}
