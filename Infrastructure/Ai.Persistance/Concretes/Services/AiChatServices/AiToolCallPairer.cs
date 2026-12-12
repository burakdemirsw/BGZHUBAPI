using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Geçmişteki araç çağrılarını sonuçlarıyla eşler: her çağrının hemen ardından kendi sonucu gelir, eşi olmayan çağrı ya
/// da sonuç atılır. OpenAI eşsiz kaydı reddeder ve o sohbette bir daha yanıt alınamaz. Eşi şu iki durumda kaybolur:
/// aynı zaman damgasıyla yazılmış eski kayıtlar (AiMessages.CreatedDate datetime, ~3 ms'ye yuvarlanır) ve araç kaydı
/// sınırının (ChatHistoryService) çiftin ortasından kesmesi.
/// </summary>
internal static class AiToolCallPairer
{
    internal static List<ChatHistoryItem> Pair(IReadOnlyList<ChatHistoryItem> history)
    {
        var result = new List<ChatHistoryItem>(history.Count);
        var toolItems = new List<ChatHistoryItem>();

        foreach (var item in history)
        {
            if (item.ItemType is ChatHistoryItemType.FunctionCall or ChatHistoryItemType.FunctionCallOutput)
            {
                toolItems.Add(item);
                continue;
            }

            // Araya giren mesaj turu kapatır; çift başka turun kaydıyla eşlenmez.
            AddPairs(toolItems, result);
            result.Add(item);
        }

        AddPairs(toolItems, result);
        return result;
    }

    private static void AddPairs(List<ChatHistoryItem> toolItems, List<ChatHistoryItem> result)
    {
        var outputs = toolItems.Where(item => item.ItemType == ChatHistoryItemType.FunctionCallOutput).ToList();

        foreach (var call in toolItems.Where(item => item.ItemType == ChatHistoryItemType.FunctionCall))
        {
            var output = outputs.FirstOrDefault(item => string.Equals(item.ToolName, call.ToolName, StringComparison.OrdinalIgnoreCase));
            if (output is null)
                continue;

            outputs.Remove(output);
            result.Add(call);
            result.Add(output);
        }

        toolItems.Clear();
    }
}
