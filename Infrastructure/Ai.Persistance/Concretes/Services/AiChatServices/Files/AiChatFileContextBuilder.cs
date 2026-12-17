#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>Sohbetteki dosya; numarası ekleniş sırasıdır ve sohbet boyunca değişmez.</summary>
internal sealed record AiChatConversationFile(int Number, AiChatAttachment Attachment)
{
    /// <summary>Metni read_file ile okunabilir.</summary>
    public bool IsReadable => Attachment.LineCount > 0;

    /// <summary>Kullanıcı eklemedi; AI bir cevabında hazırladı.</summary>
    public bool IsPrepared { get; init; }
}

/// <summary>Soruya verilecek dosyalar.</summary>
/// <param name="Files">Sohbete bugüne kadar eklenen ve AI'nın hazırladığı bütün dosyalar.</param>
/// <param name="History">Geçmiş; dosya eklenmiş sorularda dosyanın adı, son dosyalarda önizlemesi de vardır.</param>
/// <param name="QuestionParts">Bu sorudaki dosyalar; yoksa boş.</param>
internal sealed record AiChatFileContext(
    IReadOnlyList<AiChatConversationFile> Files, List<ChatHistoryItem> History, List<OpenAiContentPart> QuestionParts)
{
    public bool HasQuestionFiles => QuestionParts.Count > 0;
}

/// <summary>Sohbete eklenen dosyaları modele verilecek parçalara çevirir.</summary>
internal sealed class AiChatFileContextBuilder(IAiChatAttachmentRepository repository, IMessageRepository messageRepository, AiChatFileStore fileStore)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="questionMessageIds">Şu an cevaplanan mesajlar; dosyaları soruyla birlikte, öncekilerin dosyaları geçmişte verilir.</param>
    public async Task<AiChatFileContext> BuildAsync(
        Guid conversationId, IReadOnlyCollection<Guid> questionMessageIds, List<ChatHistoryItem> history, CancellationToken cancellationToken)
    {
        var attachments = await repository
            .GetWhere(a => a.ConversationId == conversationId && a.MessageId != null, tracking: false)
            .OrderBy(a => a.UpdatedDate).ThenBy(a => a.CreatedDate)
            .ToListAsync(cancellationToken);
        if (attachments.Count == 0)
            return new AiChatFileContext([], history, []);

        var preparedIn = await FindAnswersAsync(attachments, cancellationToken);
        var files = attachments
            .Select((attachment, index) => new AiChatConversationFile(index + 1, attachment) { IsPrepared = preparedIn.Contains(attachment.MessageId!.Value) })
            .ToList();
        var questionFiles = files.Where(file => questionMessageIds.Contains(file.Attachment.MessageId!.Value)).ToList();
        var questionParts = new List<OpenAiContentPart>();
        foreach (var file in questionFiles)
            questionParts.AddRange(await BuildQuestionPartsAsync(file, cancellationToken));

        // AI'nın hazırladığı dosya geçmişte verilmez, talimatta numarasıyla yazılır
        var earlierFiles = files.Where(file => !file.IsPrepared).Except(questionFiles).ToList();
        return new AiChatFileContext(files, await AddToHistoryAsync(history, earlierFiles, cancellationToken), questionParts);
    }

    /// <summary>Dosyaların bağlı olduğu mesajlardan AI'nın cevapları.</summary>
    private async Task<HashSet<Guid>> FindAnswersAsync(List<AiChatAttachment> attachments, CancellationToken cancellationToken)
    {
        var messageIds = attachments.Select(attachment => attachment.MessageId!.Value).Distinct().ToList();
        var source = nameof(AiMessageSource.assistant);
        return await messageRepository
            .GetWhere(message => messageIds.Contains(message.Id) && message.Source == source, tracking: false)
            .Select(message => message.Id)
            .ToHashSetAsync(cancellationToken);
    }

    /// <summary>Dosyanın modele söylenen adı, ör. <c>#2 rapor.pdf (PDF, 12 sayfa)</c>.</summary>
    internal static string Describe(AiChatConversationFile file)
    {
        var attachment = file.Attachment;
        var details = new List<string> { AiChatFileTypes.Find(attachment.FileName)?.Label ?? attachment.Kind };
        if (attachment.PageCount is { } pageCount)
            details.Add($"{pageCount} sayfa");
        if (attachment.LineCount > 0)
            details.Add($"{attachment.LineCount.ToString("N0", Turkish)} satır");
        return $"#{file.Number} {attachment.FileName} ({string.Join(", ", details)})";
    }

    private async Task<List<OpenAiContentPart>> BuildQuestionPartsAsync(AiChatConversationFile file, CancellationToken cancellationToken)
    {
        return await BuildVisualPartAsync(file, cancellationToken) is { } visual
            ? [ToTextPart(BuildTitle(file)), visual]
            : [await BuildTextPartAsync(file, cancellationToken)];
    }

    /// <summary>
    /// Önceki soruda eklenmiş dosya. Yeniden verilmezse model o cevabını dosyayı okumadan yazdığını sanır. Metni okunabilen
    /// PDF'in sayfaları yerine metni verilir: sayfalar her soruda yeniden ücretlenir.
    /// </summary>
    private async Task<List<OpenAiContentPart>> BuildRepeatedPartsAsync(AiChatConversationFile file, CancellationToken cancellationToken)
        => file.IsReadable ? [await BuildTextPartAsync(file, cancellationToken)] : await BuildQuestionPartsAsync(file, cancellationToken);

    private async Task<OpenAiContentPart> BuildTextPartAsync(AiChatConversationFile file, CancellationToken cancellationToken)
    {
        var text = await fileStore.GetTextAsync(file.Attachment, cancellationToken);
        return ToTextPart($"{BuildTitle(file)}\n{(text is null ? "(Dosya şu an okunamıyor; bunu kullanıcıya söyle.)" : BuildExcerpt(text))}");
    }

    private static string BuildTitle(AiChatConversationFile file) => $"[Ekli dosya: {Describe(file)}]";

    /// <summary>Resim ya da belge olarak verilebilen dosya; verilemiyorsa (metin, uzun PDF, okunamayan dosya) null.</summary>
    private async Task<OpenAiContentPart?> BuildVisualPartAsync(AiChatConversationFile file, CancellationToken cancellationToken)
    {
        var attachment = file.Attachment;
        var isDocument = attachment.Kind == AiChatFileKinds.Pdf
            && AiChatFileLimits.CanSendAsDocument(attachment.FileSize, attachment.PageCount ?? 0, file.IsReadable);
        if (!isDocument && attachment.Kind != AiChatFileKinds.Image)
            return null;
        if (await fileStore.GetBytesAsync(attachment, cancellationToken) is not { } content)
            return null;

        var data = $"data:{attachment.ContentType};base64,{Convert.ToBase64String(content)}";
        return isDocument
            ? new OpenAiContentPart { Type = "input_file", FileName = attachment.FileName, FileData = data }
            : new OpenAiContentPart { Type = "input_image", ImageUrl = data, Detail = "auto" };
    }

    private async Task<List<ChatHistoryItem>> AddToHistoryAsync(
        List<ChatHistoryItem> history, List<AiChatConversationFile> files, CancellationToken cancellationToken)
    {
        if (files.Count == 0)
            return history;

        var filesByMessage = files.ToLookup(file => file.Attachment.MessageId);
        var repeatedFiles = files
            .Where(file => history.Exists(item => item.Id == file.Attachment.MessageId))
            .TakeLast(AiChatFileLimits.MaxRepeatedFiles)
            .ToHashSet();

        var result = new List<ChatHistoryItem>(history.Count);
        foreach (var item in history)
        {
            var itemFiles = item.ItemType == ChatHistoryItemType.Message && item.Id is { } messageId ? filesByMessage[messageId].ToList() : [];
            if (itemFiles.Count == 0)
            {
                result.Add(item);
                continue;
            }

            var parts = new List<OpenAiContentPart>();
            foreach (var file in itemFiles)
                parts.AddRange(repeatedFiles.Contains(file) ? await BuildRepeatedPartsAsync(file, cancellationToken) : [ToTextPart(BuildTitle(file))]);
            result.Add(item with { FileParts = parts });
        }
        return result;
    }

    private static string BuildExcerpt(AiChatFileText text)
    {
        var builder = new StringBuilder();
        foreach (var table in text.Tables)
        {
            if (table.Summarize() is { } summary)
                builder.Append("Sayı özeti (").Append(table.Title).Append("): ").Append(summary).Append('\n');
        }

        var shownLines = 0;
        foreach (var line in text.Lines)
        {
            if (shownLines > 0 && builder.Length + line.Length > AiChatFileLimits.MaxExcerptCharacters)
                break;
            builder.Append(line).Append('\n');
            shownLines++;
        }

        if (shownLines < text.Lines.Count)
            builder.Append($"(İlk {shownLines} satır gösterildi, toplam {text.Lines.Count} satır; devamını {AiChatFileTool.ToolName} ile oku.)");
        if (text.IsTruncated)
            builder.Append(" (Dosya çok uzun olduğu için sonu okunamadı; bunu kullanıcıya söyle.)");
        return builder.ToString().TrimEnd();
    }

    private static OpenAiContentPart ToTextPart(string text) => new() { Type = "input_text", Text = text };
}
