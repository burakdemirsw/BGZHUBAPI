using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Modele verilecek sohbet geçmişini seçer ve sıralar. Geçmiş soruyla sayılır: soru ve cevap metinleri kısadır ve hep
/// kalır, uzun olan araç kayıtları yalnız son sorudan gelir; önceki soruların araç sonuçları cevaplarına kısa özet olarak
/// eklenir. Kayıt adediyle sayılsaydı tek sorunun araç çağrıları sınırı doldurur, AI birkaç soru öncesini unuturdu.
/// </summary>
internal static class ChatHistoryComposer
{
    /// <summary>
    /// Araç sonucu özetlerini ait oldukları cevabın sonuna ekler. Araç kayıtları cevaptan sonra yazıldığı için özet, zamanı
    /// kendinden önceki son cevaba aittir.
    /// </summary>
    /// <param name="messages">Eskiden yeniye mesajlar.</param>
    /// <param name="summaries">Eskiden yeniye özet satırları (<see cref="ChatHistoryToolSummary.Summarize"/>).</param>
    internal static List<ChatHistoryItem> AttachToolSummaries(
        IReadOnlyList<ChatHistoryItem> messages, IReadOnlyList<ChatHistoryToolSummary.Line> summaries)
    {
        var result = messages.ToList();
        if (summaries.Count == 0)
            return result;

        var linesByAnswer = new Dictionary<int, List<string>>();
        foreach (var summary in summaries)
        {
            var answerIndex = result.FindLastIndex(item => IsAnswer(item) && item.CreatedDate <= summary.CreatedDate);
            if (answerIndex < 0)
                continue;

            if (!linesByAnswer.TryGetValue(answerIndex, out var lines))
                linesByAnswer[answerIndex] = lines = [];
            lines.Add(summary.Text);
        }

        foreach (var (answerIndex, lines) in linesByAnswer)
        {
            var answer = result[answerIndex];
            result[answerIndex] = answer with { MessageText = $"{answer.MessageText}\n\n{ChatHistoryToolSummary.Format(lines)}" };
        }

        return result;
    }

    /// <summary>
    /// Son <paramref name="maxQuestions"/> cevaplanmış soruyu cevaplarıyla ve henüz cevaplanmamış mesajları bırakır.
    /// Arka arkaya yazılan kullanıcı mesajları tek soru sayılır.
    /// </summary>
    /// <param name="messages">Eskiden yeniye mesajlar.</param>
    /// <param name="maxQuestions">Tutulacak cevaplanmış soru sayısı.</param>
    internal static List<ChatHistoryItem> KeepRecentQuestions(IReadOnlyList<ChatHistoryItem> messages, int maxQuestions)
    {
        var questionStarts = FindAnsweredQuestionStarts(messages);

        return questionStarts.Count > maxQuestions
            ? messages.Skip(questionStarts[^maxQuestions]).ToList()
            : messages.ToList();
    }

    /// <summary>
    /// Araç kayıtlarının alınacağı an: cevaplanmış son sorunun yazıldığı zaman. Yanıt üretilemeyen (cevapsız kalan) sorunun
    /// araç kayıtları bundan sonra yazıldığı için onlar da kapsama girer. Mesaj yoksa <c>null</c>.
    /// </summary>
    internal static DateTime? FindToolRecordStart(IReadOnlyList<ChatHistoryItem> messages)
    {
        if (messages.Count == 0)
            return null;

        var questionStarts = FindAnsweredQuestionStarts(messages);
        return messages[questionStarts.Count > 0 ? questionStarts[^1] : 0].CreatedDate;
    }

    /// <summary>
    /// Toplam uzunluğu sınırı aşan araç kayıtlarının eskilerini atar. Sorunun son adımları (çalışan sorgu ve sonucu) en
    /// yenilerdir, önce ilk adımlar (tablo inceleme) düşer.
    /// </summary>
    /// <param name="toolRecords">Eskiden yeniye araç kayıtları.</param>
    /// <param name="maxCharacters">Argüman ve sonuç metinlerinin toplam üst sınırı.</param>
    internal static List<ChatHistoryItem> LimitToolRecords(IReadOnlyList<ChatHistoryItem> toolRecords, int maxCharacters)
    {
        var total = 0;
        var firstKept = toolRecords.Count;

        while (firstKept > 0)
        {
            var record = toolRecords[firstKept - 1];
            total += (record.MessageText?.Length ?? 0) + (record.ToolArgs?.Length ?? 0);
            if (total > maxCharacters)
                break;

            firstKept--;
        }

        return toolRecords.Skip(firstKept).ToList();
    }

    /// <summary>
    /// Mesajları ve araç kayıtlarını soru → araç çağrıları → cevap sırasına koyar. Araç kayıtları cevap mesajından sonra
    /// yazıldığı için zaman damgasına göre cevabın arkasında kalır; model önce cevabı, sonra ona götüren sorguyu görürdü.
    /// </summary>
    internal static List<ChatHistoryItem> Merge(IEnumerable<ChatHistoryItem> messages, IEnumerable<ChatHistoryItem> toolRecords)
    {
        var result = new List<ChatHistoryItem>();
        int? answerIndex = null;

        foreach (var item in messages.Concat(toolRecords).OrderBy(item => item.CreatedDate))
        {
            if (item.ItemType != ChatHistoryItemType.Message && answerIndex is { } index)
            {
                result.Insert(index, item);
                answerIndex = index + 1;
                continue;
            }

            answerIndex = IsAnswer(item) ? result.Count : null;
            result.Add(item);
        }

        return result;
    }

    /// <summary>Cevabı olan soruların ilk mesajının sırası (eskiden yeniye).</summary>
    private static List<int> FindAnsweredQuestionStarts(IReadOnlyList<ChatHistoryItem> messages)
    {
        var starts = new List<int>();
        int? openQuestion = null;

        for (var index = 0; index < messages.Count; index++)
        {
            if (!IsAnswer(messages[index]))
            {
                openQuestion ??= index;
                continue;
            }

            if (openQuestion is { } start)
                starts.Add(start);

            openQuestion = null;
        }

        return starts;
    }

    private static bool IsAnswer(ChatHistoryItem item)
        => item.ItemType == ChatHistoryItemType.Message
            && string.Equals(item.Source, nameof(AiMessageSource.assistant), StringComparison.OrdinalIgnoreCase);
}
