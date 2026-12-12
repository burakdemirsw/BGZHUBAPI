using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Yanıtın listesini, kayıtlı çağrı bilgisinden (<see cref="AiChatExportSource"/>) yeniden okuyup Excel'e yazar. Araç ve
/// argümanlar istemciden alınmaz; aracın hâlâ açık ve okuma aracı olduğunu <see cref="IAiChatListReader"/> her indirmede
/// yeniden denetler.
/// </summary>
public sealed class AiChatExportService(
    IConversationService conversationService,
    IMessageRepository messageRepository,
    IAiChatListReader listReader,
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
            var list = await listReader.ReadAsync(companyId, source.ToolName, source.Arguments, cancellationToken);

            if (!list.Success)
            {
                logger.LogWarning("Excel için liste okunamadı. Tool={ToolName}, Error={Error}", source.ToolName, list.ErrorMessage);
                throw AppErrors.AiChatExportFailed;
            }

            return list.Records.Count == 0
                ? throw AppErrors.AiChatExportEmpty
                : ExportFileBuilder.Build(ExportSheetBuilder.Build(list), list.Title, DateTime.UtcNow + TurkeyOffset, list.IsTruncated);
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
}
