using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Tool'ların kullanıcı talebini karşılayamadığı durumları tespit eder (saf fonksiyon).
/// Tespit edilen tür AiToolGapService ile kaydedilir; türün kaydedilip kaydedilmeyeceği AiToolGapReasons.IsActive ile yönetilir.
/// </summary>
internal static class AiToolGapDetector
{
    // Kategori/tool adları Türkçe olabilir; kayıt panelde okunacağı için karakterler kaçışlanmaz.
    private static readonly JsonSerializerOptions ContextJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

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
    /// Tool seçimi sonrası: mesaj veri talebi gibi görünüyor ama modele sunulacak uygun tool yoksa türü ve bağlamı döner.
    /// </summary>
    internal static (AiToolGapReasonCode Reason, string? ContextJson)? DetectSelectionGap(
        string message,
        bool isNebim,
        NebimToolSelectionResponse toolSelection,
        int marketplaceToolCount)
    {
        if (isNebim)
        {
            if (toolSelection.HasToolMatch || !IsPotentialDataRequest(message))
                return null;

            var reason = toolSelection.HasCategoryMatch
                ? AiToolGapReasonCode.NoMatchingToolInMatchedCategories
                : AiToolGapReasonCode.NoMatchingCategory;

            var contextJson = JsonSerializer.Serialize(
                new { matchedCategories = toolSelection.MatchedCategoryNames, candidateTools = toolSelection.CandidateToolNames },
                ContextJsonOptions);

            return (reason, contextJson);
        }

        return marketplaceToolCount == 0 && IsPotentialDataRequest(message)
            ? (AiToolGapReasonCode.ExtensionHasNoTools, null)
            : null;
    }

    /// <summary>
    /// Tool çağrısı sonrası: hata döndüyse ToolExecutionFailed, başarılı ama boşsa ToolReturnedNoData.
    /// </summary>
    internal static AiToolGapReasonCode? DetectExecutionGap(NebimToolExecutionResponse execution)
    {
        if (!execution.Success)
            return AiToolGapReasonCode.ToolExecutionFailed;

        return execution.RowCount == 0 ? AiToolGapReasonCode.ToolReturnedNoData : null;
    }

    /// <summary>
    /// Tool döngüsü limitinde çalışan tool'ların listesini kayıt bağlamı olarak üretir.
    /// </summary>
    internal static string BuildRoundLimitContext(int maxRounds, IEnumerable<string> executedToolNames)
        => JsonSerializer.Serialize(new { maxRounds, executedTools = executedToolNames.ToList() }, ContextJsonOptions);

    private static bool IsPotentialDataRequest(string message)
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
}
