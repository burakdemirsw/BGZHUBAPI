#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;

/// <param name="Question">Kullanıcının mesajı.</param>
/// <param name="Files">Sohbetin dosyaları; bu soruda hazırlananlar dahil.</param>
/// <param name="Outcome">Hazırlanan dosya ve harcama buraya yazılır.</param>
/// <param name="OnNote">Düzenleyenin ara cümleleri.</param>
internal sealed record AiChatFileEditContext(
    Guid CompanyId,
    Guid UserId,
    Guid ConversationId,
    string Question,
    IReadOnlyList<AiChatConversationFile> Files,
    AiChatAnswerOutcome Outcome,
    Action<string> OnNote);

/// <summary>
/// AI Sohbet'in dosya düzenleme aracı: sohbete eklenen dosyayı Claude'a düzenletir (<see cref="AiChatFileEditor"/>), hazırlanan
/// dosyayı saklar. Asıl dosya değişmez; yeni dosya sohbetin sonraki dosyası olur, üzerinde yeniden çalışılabilir.
/// </summary>
internal sealed partial class AiChatFileEditTool(
    AiChatFileEditor editor,
    AiChatFileStore fileStore,
    IAiChatAttachmentService attachmentService,
    IAiChatListReader listReader,
    ILogger<AiChatFileEditTool> logger)
{
    internal const string ToolName = "edit_file";
    private const string RouteType = "file";
    private const int MaxFiles = 5;
    private const int MaxLists = 3;
    private const int MaxEditsPerQuestion = 3;
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    private static readonly JsonSerializerOptions ArgumentJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };
    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record EditArguments(List<int>? Files, string? Instruction, List<string>? Lists);

    /// <summary>Düzenleyene verilen dosya.</summary>
    /// <param name="OriginalStem">Dosyanın sohbetteki adı, uzantısız; firmanın listesinde null.</param>
    private sealed record InputFile(ClaudeFile File, string Description, string? OriginalStem);

    /// <param name="Files">Hazırlanan dosyalar, sohbetteki numarasıyla.</param>
    /// <param name="Summary">Düzenleyenin özeti.</param>
    /// <param name="NotDelivered">Hazırlanan ama verilemeyen dosyalar ve nedenleri.</param>
    private sealed record EditResult(bool Success, IReadOnlyList<string> Files, string? Summary, IReadOnlyList<string>? NotDelivered);

    /// <summary>Modelin düzeltebileceği ya da kullanıcıya söyleyeceği durum.</summary>
    private sealed class EditException(string message) : Exception(message);

    public static bool IsEditTool(string? toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Aracın tanımı.</summary>
    public static OpenAiTool GetTool() => new()
    {
        Name = ToolName,
        Description = "Sohbetteki dosyayı (Excel, CSV, Word, PDF, metin) kullanıcının istediği gibi düzenler ve yeni dosyayı cevabın altına indirilebilir olarak ekler; "
            + "asıl dosya değişmez. Satır ya da kolon ekleme / silme, hesap ve formül, sıralama, süzme, biçim, metin değiştirme, çeviri, dosyaları birleştirme ya da bölme, "
            + "başka türe çevirme (ör. Excel'den PDF'e) yapılır. Birkaç dakika sürebilir; aynı dosyadaki bütün değişiklikleri tek çağrıda iste.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["files"] = new()
                {
                    Type = "array",
                    Description = $"Düzenlenecek ya da yararlanılacak dosyaların numaraları (#1 için 1); en çok {MaxFiles}.",
                    Items = new OpenAiPropertyDefinition { Type = "integer" }
                },
                ["instruction"] = new() { Type = "string", Description = "Yapılacak iş, tek başına anlaşılır ve eksiksiz: hangi sayfa, kolon, satırlar; ne yazılacak; nasıl hesaplanacak." },
                ["lists"] = new()
                {
                    Type = "array",
                    Description = $"Dosyaya yazılacak bilgi bu soruda çağırdığın bir liste aracından gelecekse aracın adı; listenin tamamı düzenleyene verilir. En çok {MaxLists}.",
                    Items = new OpenAiPropertyDefinition { Type = "string" }
                }
            },
            Required = ["files", "instruction"]
        }
    };

    /// <summary>İptalde hata fırlatır; yapılamayan iş başarısız sonuç olarak döner.</summary>
    public async Task<NebimToolExecutionResponse> ExecuteAsync(AiChatFileEditContext context, string argumentsJson, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            if (context.Outcome.ToolExecutions.Count(execution => IsEditTool(execution.ToolName)) >= MaxEditsPerQuestion)
                throw new EditException($"Bir soruda dosya en çok {MaxEditsPerQuestion} kez düzenlenir. Eldeki sonucu kullanıcıya söyle, kalanını sonraki mesajda yapabileceğini belirt.");

            var arguments = ReadArguments(argumentsJson);
            var inputs = await ReadFilesAsync(context, arguments.Files!, cancellationToken);
            inputs.AddRange(await ReadListsAsync(context, arguments.Lists ?? [], cancellationToken));
            var files = WithUniqueNames(inputs);

            var result = await editor.EditAsync(
                new AiChatFileEditJob(
                    context.CompanyId, context.UserId, context.ConversationId,
                    AiChatFileEditInstructions.Editor,
                    AiChatFileEditInstructions.BuildTask(arguments.Instruction!, context.Question, files.Select(file => (file.File.FileName, file.Description))),
                    files.ConvertAll(file => file.File),
                    context.OnNote),
                cancellationToken);

            var call = result.Call;
            context.Outcome.Usage.Add(call.InputTokens, call.OutputTokens, result.CostUsd);
            return call.IsSuccess
                ? await SaveAsync(context, files, result, cancellationToken)
                : throw new EditException(call.Text is null
                    ? "Dosya şu an düzenlenemedi. Kullanıcıya birazdan yeniden denemesini söyle; değişikliği yapmış gibi yazma."
                    : $"Dosya hazırlanamadı. Düzenleyenin açıklaması: {call.Text}");
        }
        catch (EditException ex)
        {
            return new NebimToolExecutionResponse(false, ToolName, ToolName, RouteType, string.Empty, null, null, ex.Message);
        }
    }

    private static EditArguments ReadArguments(string argumentsJson)
    {
        EditArguments? arguments;
        try
        {
            arguments = JsonSerializer.Deserialize<EditArguments>(argumentsJson, ArgumentJsonOptions);
        }
        catch (JsonException)
        {
            throw new EditException("İstek okunamadı; files alanını sayı listesi, instruction alanını metin olarak gönder.");
        }

        if (arguments?.Files is not { Count: > 0 and <= MaxFiles })
            throw new EditException($"files alanına düzenlenecek dosyaların numaralarını yaz (en çok {MaxFiles}).");
        if (string.IsNullOrWhiteSpace(arguments.Instruction))
            throw new EditException("instruction alanı boş; yapılacak işi yaz.");
        return arguments.Lists is { Count: > MaxLists } ? throw new EditException($"En çok {MaxLists} liste verilebilir.") : arguments;
    }

    private async Task<List<InputFile>> ReadFilesAsync(AiChatFileEditContext context, List<int> numbers, CancellationToken cancellationToken)
    {
        var inputs = new List<InputFile>();
        foreach (var number in numbers.Distinct())
        {
            var file = context.Files.FirstOrDefault(candidate => candidate.Number == number)
                ?? throw new EditException($"#{number} numaralı dosya yok. Sohbetteki dosyalar: {string.Join("; ", context.Files.Select(AiChatFileContextBuilder.Describe))}");
            var attachment = file.Attachment;
            var content = await fileStore.GetBytesAsync(attachment, cancellationToken)
                ?? throw new EditException($"{attachment.FileName} şu an okunamıyor; kullanıcıdan dosyayı yeniden eklemesini iste.");

            var stem = Path.GetFileNameWithoutExtension(attachment.FileName);
            inputs.Add(new InputFile(
                new ClaudeFile(ExportFileBuilder.ToFileName(stem) + GetExtension(attachment), attachment.ContentType, content),
                $"kullanıcının dosyası, asıl adı \"{attachment.FileName}\"",
                stem));
        }
        return inputs;
    }

    /// <summary>Bu soruda okunan listeler, bütün kayıtlarıyla: araç sonucunda modele yalnız ilk kayıtlar gider.</summary>
    private async Task<List<InputFile>> ReadListsAsync(AiChatFileEditContext context, List<string> toolNames, CancellationToken cancellationToken)
    {
        var inputs = new List<InputFile>();
        foreach (var toolName in toolNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var arguments = AiChatExportSourceBuilder.GetArguments(toolName, context.Outcome.ToolExecutions);
            if (arguments.Count == 0)
                throw new EditException($"{toolName} bu soruda liste getirmedi. Önce listeyi getir; liste vermeyen aracın sonucunu instruction içinde yaz.");

            try
            {
                var list = await listReader.ReadAsync(context.CompanyId, toolName, arguments, cancellationToken);
                if (!list.Success || list.Records.Count == 0)
                    throw new EditException($"{toolName} listesinin tamamı okunamadı: {list.ErrorMessage ?? "kayıt yok"}");

                var export = ExportFileBuilder.Build(ExportSheetBuilder.Build(list), list.Title, DateTime.UtcNow + TurkeyOffset, list.IsTruncated);
                inputs.Add(new InputFile(
                    new ClaudeFile(export.FileName, export.ContentType, export.Content),
                    $"yararlanılacak firma verisi, {list.Title} ({export.RowCount} satır{(list.IsTruncated ? ", liste çok uzun olduğu için sonu yok" : string.Empty)}); teslim edilmez",
                    null));
            }
            catch (AppException ex)
            {
                throw new EditException($"{toolName} listesi okunamadı: {ex.Message}");
            }
        }
        return inputs;
    }

    /// <summary>Resim JPEG'e çevrilip saklanır, adı eski uzantısıyla kalır.</summary>
    private static string GetExtension(AiChatAttachment attachment)
        => attachment.Kind == AiChatFileKinds.Image ? ".jpg" : Path.GetExtension(attachment.FileName).ToLowerInvariant();

    /// <summary>Uzantısız adlar birbirinden farklı olur: hazırlanan dosya asıl adını bu addan bulur.</summary>
    private static List<InputFile> WithUniqueNames(List<InputFile> inputs)
    {
        var stems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return inputs.ConvertAll(input =>
        {
            var name = Path.GetFileNameWithoutExtension(input.File.FileName);
            var stem = name;
            for (var number = 2; !stems.Add(stem); number++)
                stem = $"{name}-{number}";
            return input with { File = input.File with { FileName = stem + Path.GetExtension(input.File.FileName) } };
        });
    }

    private async Task<NebimToolExecutionResponse> SaveAsync(
        AiChatFileEditContext context, List<InputFile> inputs, ClaudeFileEditResult result, CancellationToken cancellationToken)
    {
        var originalStems = inputs
            .Where(input => input.OriginalStem is not null)
            .ToDictionary(input => Path.GetFileNameWithoutExtension(input.File.FileName), input => input.OriginalStem!, StringComparer.OrdinalIgnoreCase);
        var takenNames = context.Files.Select(file => file.Attachment.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var notDelivered = result.OversizedFileNames
            .Select(name => $"{name}: dosya {AnthropicFileEditClient.MaxFileBytes / (1024 * 1024)} MB'ı aşıyor")
            .ToList();
        var saved = new List<AiChatConversationFile>();

        foreach (var file in result.Files)
        {
            var name = BuildDisplayName(file.FileName, originalStems, takenNames);
            try
            {
                var attachment = await attachmentService.AddPreparedAsync(context.CompanyId, context.UserId, name, file.Content, cancellationToken);
                saved.Add(new AiChatConversationFile(context.Files.Count + saved.Count + 1, attachment) { IsPrepared = true });
                takenNames.Add(attachment.FileName);
            }
            catch (AppException ex)
            {
                logger.LogWarning("Hazırlanan dosya sohbete eklenemedi. ConversationId={ConversationId}, Error={ErrorCode}", context.ConversationId, ex.ErrorCode);
                notDelivered.Add($"{name}: {ex.Message}");
            }
        }

        if (saved.Count == 0)
            throw new EditException($"Dosya hazırlandı ama verilemedi. {string.Join("; ", notDelivered)}");

        context.Outcome.PreparedFiles.AddRange(saved);
        var response = new EditResult(
            true, saved.ConvertAll(AiChatFileContextBuilder.Describe), result.Call.Text, notDelivered.Count > 0 ? notDelivered : null);
        return new NebimToolExecutionResponse(true, ToolName, ToolName, RouteType, string.Empty, saved.Count, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(response, ModelJsonOptions)
        };
    }

    /// <summary>
    /// Ekranda görünecek ad: düzenlenen dosya asıl adını alır, aynı adlı dosya varsa sonuna "(düzenlenmiş)" eklenir; düzenleyenin
    /// verdiği yeni ad değişmez.
    /// </summary>
    private static string BuildDisplayName(string outputName, IReadOnlyDictionary<string, string> originalStems, IReadOnlySet<string> takenNames)
    {
        var extension = Path.GetExtension(outputName).ToLowerInvariant();
        var outputStem = Path.GetFileNameWithoutExtension(outputName);
        var stem = originalStems.TryGetValue(outputStem, out var originalStem) ? EditedSuffixPattern().Replace(originalStem, string.Empty) : outputStem;

        var name = stem + extension;
        for (var number = 1; takenNames.Contains(name); number++)
            name = $"{stem} (düzenlenmiş{(number == 1 ? string.Empty : $" {number}")}){extension}";
        return name;
    }

    [GeneratedRegex(@" \(düzenlenmiş( \d+)?\)$", RegexOptions.CultureInvariant)]
    private static partial Regex EditedSuffixPattern();
}
