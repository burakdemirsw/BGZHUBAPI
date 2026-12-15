#nullable enable

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>Dosyanın modele hangi ölçüde verileceği.</summary>
internal static class AiChatFileLimits
{
    /// <summary>Bu boyuta kadar PDF belge olarak verilir (model sayfaları görür); üstü yalnız metniyle okunur.</summary>
    internal const int MaxDocumentBytes = 8 * 1024 * 1024;

    /// <summary>Metni okunabilen PDF bu sayfaya kadar belge olarak verilir; uzunu read_file ile parça parça okunur.</summary>
    internal const int MaxDocumentPages = 15;

    /// <summary>Taranmış PDF'in metni yoktur, yalnız belge olarak okunabilir.</summary>
    internal const int MaxScannedPages = 20;

    /// <summary>Önceki sorularda eklenmiş dosyalardan en son bu kadarı geçmişte yeniden verilir; öncekilerin yalnız adı yazılır.</summary>
    internal const int MaxRepeatedFiles = 4;

    /// <summary>Soruyla birlikte verilen önizleme; dosyanın tamamı read_file ile okunur.</summary>
    internal const int MaxExcerptCharacters = 6_000;

    internal static bool CanSendAsDocument(long fileSize, int pageCount, bool hasText)
        => fileSize <= MaxDocumentBytes && pageCount <= (hasText ? MaxDocumentPages : MaxScannedPages);
}
