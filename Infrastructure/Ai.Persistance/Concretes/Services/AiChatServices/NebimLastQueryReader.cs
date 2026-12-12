using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Domain.Enums;
using Extension.Application.Services.Nebim;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Sohbette en son sonuç getiren özel sorguyu bulur. Modele yalnız son sorunun araç çağrıları verildiği için birkaç soru önceki
/// tablo "bunu kaydet" ya da "raporu güncelle" denince buradan okunur.
/// </summary>
internal sealed class NebimLastQueryReader(IAiMessageRepository aiMessageRepository)
{
    private const int MaxRecords = 40;

    /// <param name="ToolName"><c>run_query</c> ya da <c>run_custom_query</c>.</param>
    internal sealed record LastQuery(string ToolName, string ArgumentsJson);

    internal async Task<LastQuery?> FindAsync(NebimCustomQueryChatContext context, CancellationToken cancellationToken = default)
    {
        // Bu turun çağrıları veritabanına cevaptan sonra yazılır.
        var current = context.PreviousExecutions.LastOrDefault(execution => execution.Success && IsQuery(execution.ToolName));
        if (current?.ArgumentsJson is { } currentArguments)
            return new LastQuery(current.ToolName, currentArguments);

        var callSource = nameof(AiMessageSource.function_call);
        var records = await aiMessageRepository
            .GetWhere(message => message.ConversationId == context.ConversationId
                && (message.ToolName == NebimCustomQueryTools.RunOnce || message.ToolName == NebimCustomQueryTools.Run), tracking: false)
            .OrderByDescending(message => message.CreatedDate)
            .Take(MaxRecords)
            .Select(message => new { message.Source, message.ToolName, message.ToolArgs, message.MessageText })
            .ToListAsync(cancellationToken);

        // Yeniden eskiye gidildiği için çağrının sonucu kendisinden önce gelir.
        var isSuccessful = false;
        foreach (var record in records)
        {
            if (record.Source != callSource)
                isSuccessful = IsSuccessful(record.MessageText);
            else if (isSuccessful && record is { ToolName: { } toolName, ToolArgs: { } arguments })
                return new LastQuery(toolName, arguments);
            else
                isSuccessful = false;
        }

        return null;
    }

    private static bool IsQuery(string toolName) => NebimCustomQueryTools.IsRunOnce(toolName) || NebimCustomQueryTools.IsRun(toolName);

    private static bool IsSuccessful(string? resultJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(resultJson) ? "{}" : resultJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("success", out var success)
                && success.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
