using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <inheritdoc />
    public Task<OpenAiTool> GetToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken = default)
        => marketplaceListReader.CanRead(toolName)
            ? GetMarketplaceToolAsync(companyId, toolName, cancellationToken)
            : GetErpToolAsync(companyId, toolName, cancellationToken);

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
        var tool = await GetToolAsync(companyId, toolName, cancellationToken);

        return marketplaceListReader.CanRead(toolName)
            ? await marketplaceListReader.ReadAllAsync(companyId, tool.Name, arguments, cancellationToken)
            : await ErpListReader.ReadAllAsync(nebimToolRouter, companyId, tool, arguments, cancellationToken);
    }

    private async Task<OpenAiTool> GetMarketplaceToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
    {
        // Eklenti kapatılmış ya da aracın izni kaldırılmış olabilir.
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        foreach (var extension in extensions)
        {
            var tool = MarketplaceExtensionTools.Resolve(marketplaceToolRouter, extension)
                .FirstOrDefault(candidate => candidate.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
            if (tool is null)
                continue;

            var access = await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
            return access.AllowedToolNames.Contains(tool.Name) ? tool : throw AppErrors.AiChatExportToolUnavailable;
        }

        throw AppErrors.AiChatExportToolUnavailable;
    }

    private async Task<OpenAiTool> GetErpToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
    {
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        var hasErp = extensions.Any(extension => extension.Code.Equals(AiChatExtensionLoader.ErpExtensionCode, StringComparison.OrdinalIgnoreCase));

        var tool = hasErp
            ? (await nebimToolRouter.GetToolsByNamesAsync(companyId, [toolName], cancellationToken)).FirstOrDefault()
            : null;

        // Sorgu hazırlama araçları (tablo yapısı, sorgu kaydı) okuma tipindedir ama liste değildir.
        return tool is null || NebimCustomQueryTools.IsPreparation(tool.Name) || ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Write
            ? throw AppErrors.AiChatExportToolUnavailable
            : tool;
    }
}
