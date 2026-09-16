using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Application.Services.Nebim;
using Domain.Entities;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Sistem yönergelerini (prompt + dinamik guidance) üretir ve
/// "eksik tool" tespiti için mesaj sınıflandırması yapar.
/// </summary>
internal static class AiChatInstructionBuilder
{
    private const string MissingToolGuidanceProp = "assistant_missing_tool_guidance";
    private const string InnerProcessCodeResolutionGuidanceProp = "assistant_inner_process_code_resolution_guidance";
    private const string ToolResultCompressionGuidanceProp = "assistant_tool_result_compression_guidance";
    private const string InvoicePdfWorkflowGuidanceProp = "assistant_invoice_pdf_workflow_guidance";
    private const string TurkishSummaryGuidanceProp = "assistant_turkish_summary_guidance";

    /// <summary>
    /// Sıra önemlidir: yönergeler bu sırayla instructions'a eklenir.
    /// AppliesWhenToolMissing=true olanlar yalnızca tool eşleşmesi yokken eklenir.
    /// </summary>
    private static readonly GuidanceDefinition[] Guidances =
    [
        new(MissingToolGuidanceProp,
            "If the user requests Nebim data but no suitable Nebim tool exists, clearly explain that this query is not yet defined in the system. Do not invent data or tool results.",
            AppliesOnlyWhenToolMissing: true),
        new(InnerProcessCodeResolutionGuidanceProp,
            "For queries that require InnerProcessCode (such as warehouse transfer scenarios), validate the code before calling get_inner_list_by_innerprocesscode_startdate_enddate. First inspect related transaction lines with get_inner_process_lines for the relevant period; if needed, verify code-description mapping with list_all_inner_process_description. Continue only with a verified InnerProcessCode. If it cannot be verified, do not invent data and ask the user for the exact code."),
        new(ToolResultCompressionGuidanceProp,
            "Tool outputs can be truncated for model input safety. When a tool response contains rowCount, previewRowCount or omittedRowCount metadata, clearly state that only a preview is shown. If previewType is array, rely on structured table or Excel export for the full dataset; if previewType is object/scalar/text, summarize the single payload directly instead of forcing list/table wording."),
        new(InvoicePdfWorkflowGuidanceProp,
            "If the user asks for an invoice PDF/e-document, continue calling relevant tools until the request is fully resolved. If an intermediate tool returns invoice numbers, do not stop at listing invoices; call the invoice-detail tool with that invoice number to retrieve PDF/e-document fields when available."),
        new(TurkishSummaryGuidanceProp,
            "Respond in English (en-US). The top summary text must always be English. Keep tool names/keys unchanged, and keep all explanatory narrative in English.")
    ];

    private static readonly HashSet<string> GuidanceProps = new(Guidances.Select(x => x.Prop), StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> GreetingTokens =
    [
        "merhaba", "selam", "günaydın", "gunaydin", "iyi", "aksamlar", "teşekkürler", "tesekkurler", "tamam"
    ];

    private static readonly HashSet<string> DataRequestKeywords =
    [
        "ara", "bak", "bakiye", "belge", "bul", "cari", "durum", "fatura", "getir", "göster", "goster",
        "hareket", "hesap", "irsaliye", "kaç", "kac", "liste", "listele", "müşteri", "musteri", "ödeme",
        "odeme", "rapor", "satış", "satis", "sevkiyat", "sipariş", "siparis", "sorgu", "stok", "tahsilat",
        "ürün", "urun"
    ];

    /// <summary>
    /// Bilgi tabanı kaydının prompt metni yerine dinamik yönerge olarak kullanılıp kullanılmayacağını belirtir.
    /// </summary>
    internal static bool IsGuidanceProp(string? prop) => prop is not null && GuidanceProps.Contains(prop);

    /// <summary>
    /// Bilgi tabanı metinlerini runtime bağlamıyla birleştirip tek bir sistem prompt'u üretir.
    /// </summary>
    internal static List<Prompt> BuildPrompts(Guid companyId, IEnumerable<string?> knowledgeTexts)
    {
        return
        [
            new Prompt
            {
                Id = Guid.Empty,
                CompanyId = companyId,
                UserId = null,
                PromptText = AiAssistantBaseKnowledgeBuilder.BuildPromptText(knowledgeTexts),
                ShortDescription = "Runtime assistant instructions",
                Order = 1,
                IsFirst = true
            }
        ];
    }

    /// <summary>
    /// Temel yönergelere dinamik guidance bloklarını ekler. Şirket bilgi tabanında override varsa o kullanılır.
    /// </summary>
    internal static string BuildInstructions(string? baseInstructions, bool hasToolMatch, IReadOnlyDictionary<string, string> guidanceMap)
    {
        var sections = new List<string>();
        if (!string.IsNullOrWhiteSpace(baseInstructions))
            sections.Add(baseInstructions);

        foreach (var guidance in Guidances)
        {
            if (guidance.AppliesOnlyWhenToolMissing && hasToolMatch)
                continue;

            sections.Add(guidanceMap.TryGetValue(guidance.Prop, out var overrideText) ? overrideText : guidance.DefaultText);
        }

        return string.Join("\n\n", sections);
    }

    /// <summary>
    /// Tool eşleşmesi yokken mesajın veri talebi olma ihtimalini değerlendirir; eksik tool kaydı için kullanılır.
    /// </summary>
    internal static bool ShouldSaveMissingToolRequest(string message, NebimToolSelectionResponse toolSelection)
        => !toolSelection.HasToolMatch && IsPotentialNebimDataRequest(message);

    internal static string? SerializeList(List<string> values)
        => values.Count == 0 ? null : JsonSerializer.Serialize(values);

    private static bool IsPotentialNebimDataRequest(string message)
    {
        var tokens = NormalizeText(message)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        if (tokens.Count == 0)
            return false;

        if (tokens.Count <= 3 && tokens.All(GreetingTokens.Contains))
            return false;

        if (message.Contains('?') && tokens.Count >= 3)
            return true;

        if (tokens.Any(token => token.Any(char.IsDigit)))
            return true;

        return tokens.Any(DataRequestKeywords.Contains);
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = value
            .Trim()
            .ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ')
            .ToArray();

        return new string(chars);
    }

    private sealed record GuidanceDefinition(string Prop, string DefaultText, bool AppliesOnlyWhenToolMissing = false);
}
