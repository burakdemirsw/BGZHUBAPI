using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Yanıtın listesini, kayıtlı çağrı bilgisinden (<see cref="AiChatExportSource"/>) yeniden okuyup Excel'e yazar. Araç ve
/// argümanlar istemciden alınmaz; aracın hâlâ açık ve okuma aracı olduğu her indirmede yeniden denetlenir.
/// </summary>
public sealed class AiChatExportService(
    IConversationService conversationService,
    IMessageRepository messageRepository,
    IAiChatContextService contextService,
    IMarketplaceToolRouter marketplaceToolRouter,
    IMarketplaceListReader marketplaceListReader,
    INebimToolRouter nebimToolRouter,
    IExtensionToolPermissionService toolPermissionService,
    ILogger<AiChatExportService> logger) : IAiChatExportService
{
    private const int MaxConcurrentExports = 4;
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    // Büyük liste bellekte kurulur ve sağlayıcıya art arda istek atar; aynı anda sınırlı sayıda dosya hazırlanır.
    private static readonly SemaphoreSlim ExportSlots = new(MaxConcurrentExports);

    /// <inheritdoc />
    public async Task<AiChatExportFile> ExportAsync(Guid userId, AiChatExportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var source = await FindSourceAsync(request, cancellationToken) ?? throw AppErrors.AiChatExportNotFound;

        await ExportSlots.WaitAsync(cancellationToken);
        try
        {
            var list = source.RouteType == AiChatRenderPayloadBuilder.MarketplaceSelectRouteType
                ? await ReadMarketplaceListAsync(companyId, source, cancellationToken)
                : await ReadErpListAsync(companyId, source, cancellationToken);

            if (!list.Success)
            {
                logger.LogWarning("Excel için liste okunamadı. Tool={ToolName}, Error={Error}", source.ToolName, list.ErrorMessage);
                throw AppErrors.AiChatExportFailed;
            }

            return list.Records.Count == 0 ? throw AppErrors.AiChatExportEmpty : BuildFile(list);
        }
        finally
        {
            ExportSlots.Release();
        }
    }

    private async Task<AiChatExportSource?> FindSourceAsync(AiChatExportRequest request, CancellationToken cancellationToken)
    {
        var payloadJson = await messageRepository
            .GetWhere(message => message.Id == request.MessageId && message.ConversationId == request.ConversationId, tracking: false)
            .Select(message => message.RenderPayloadJson)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(payloadJson)
            ? null
            : JsonSerializer.Deserialize<AiChatRenderPayload>(payloadJson)?.Export;
    }

    private async Task<MarketplaceListResult> ReadMarketplaceListAsync(Guid companyId, AiChatExportSource source, CancellationToken cancellationToken)
    {
        // Eklenti kapatılmış ya da aracın izni kaldırılmış olabilir.
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        var extension = extensions.FirstOrDefault(candidate => MarketplaceExtensionTools
            .Resolve(marketplaceToolRouter, candidate)
            .Any(tool => tool.Name.Equals(source.ToolName, StringComparison.OrdinalIgnoreCase)));

        if (extension is null || !marketplaceListReader.CanRead(source.ToolName))
            throw AppErrors.AiChatExportToolUnavailable;

        var access = await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
        if (!access.AllowedToolNames.Contains(source.ToolName))
            throw AppErrors.AiChatExportToolUnavailable;

        return await marketplaceListReader.ReadAllAsync(companyId, source.ToolName, source.Arguments, cancellationToken);
    }

    private async Task<MarketplaceListResult> ReadErpListAsync(Guid companyId, AiChatExportSource source, CancellationToken cancellationToken)
    {
        var extensions = await contextService.GetActiveExtensionsAsync(companyId, cancellationToken);
        var hasErp = extensions.Any(extension => extension.Code.Equals(AiChatService.NebimExtensionCode, StringComparison.OrdinalIgnoreCase));

        var tool = hasErp
            ? (await nebimToolRouter.GetToolsByNamesAsync(companyId, [source.ToolName], cancellationToken)).FirstOrDefault()
            : null;

        if (tool is null || ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Write)
            throw AppErrors.AiChatExportToolUnavailable;

        return await ErpListReader.ReadAllAsync(nebimToolRouter, companyId, tool, source.Arguments, cancellationToken);
    }

    private static AiChatExportFile BuildFile(MarketplaceListResult list)
    {
        var preparedAt = DateTime.UtcNow + TurkeyOffset;
        var sheet = ExportSheetBuilder.Build(list);
        var content = ExportWorkbookWriter.Write(sheet, list.Title, preparedAt, list.IsTruncated);

        return new AiChatExportFile(
            $"{ToFileName(list.Title)}-{preparedAt.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}.xlsx",
            ExportWorkbookWriter.ContentType,
            content,
            sheet.RecordCount,
            sheet.Rows.Count,
            list.IsTruncated);
    }

    /// <summary>"Trendyol Siparişleri" → "trendyol-siparisleri".</summary>
    private static string ToFileName(string title)
    {
        var name = new StringBuilder(title.Length);
        foreach (var character in title.Replace('ı', 'i').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(character))
                name.Append(char.ToLowerInvariant(character));
            else if (character == ' ')
                name.Append('-');
        }

        return name.ToString();
    }
}
