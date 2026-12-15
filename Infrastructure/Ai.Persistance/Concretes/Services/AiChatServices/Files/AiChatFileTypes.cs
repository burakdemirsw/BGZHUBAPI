#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ai.Application.DTOs.Chat;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>Sohbete eklenebilen dosya türü.</summary>
/// <param name="Label">Modele ve kullanıcıya söylenen adı.</param>
/// <param name="MatchesHeader">Dosyanın içeriği gerçekten bu tür mü.</param>
/// <param name="Read">Metnini çıkaran; resimde null.</param>
internal sealed record AiChatFileType(
    string Kind, string Label, string ContentType, int MaxBytes, Func<byte[], bool> MatchesHeader, Func<byte[], AiChatFileText>? Read);

/// <summary>İzinli dosya türleri, uzantısına göre. Yeni tür buraya eklenir.</summary>
internal static class AiChatFileTypes
{
    private const int Megabyte = 1024 * 1024;
    private const int MaxFileBytes = 15 * Megabyte;
    private const int MaxTableBytes = 5 * Megabyte;

    internal const string AllowedTypesText = "resim (JPG, PNG, WebP), PDF, Excel (.xlsx), CSV, Word (.docx) ve metin (.txt)";

    // Resmi IImageNormalizer doğrular ve JPEG'e çevirir
    private static readonly AiChatFileType Image = new(AiChatFileKinds.Image, "resim", "image/jpeg", MaxFileBytes, _ => true, null);

    private static readonly IReadOnlyDictionary<string, AiChatFileType> Types = new Dictionary<string, AiChatFileType>(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = Image,
        [".jpeg"] = Image,
        [".png"] = Image,
        [".webp"] = Image,
        [".pdf"] = new(AiChatFileKinds.Pdf, "PDF", "application/pdf", MaxFileBytes, content => StartsWith(content, "%PDF"u8), PdfFileReader.Read),
        [".xlsx"] = new(AiChatFileKinds.Sheet, "Excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", MaxTableBytes, IsZip, ExcelFileReader.Read),
        [".csv"] = new(AiChatFileKinds.Sheet, "CSV", "text/csv", MaxTableBytes, IsText, CsvFileReader.Read),
        [".docx"] = new(AiChatFileKinds.Document, "Word", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", MaxFileBytes, IsZip, WordFileReader.Read),
        [".txt"] = new(AiChatFileKinds.Text, "metin", "text/plain", MaxTableBytes, IsText, TextFileReader.Read),
    };

    /// <summary>Okunamayan ama okunabilir biçimde yeniden kaydedilebilecek dosyalar.</summary>
    private static readonly IReadOnlyDictionary<string, string> SaveAsHints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".xls"] = "Eski Excel dosyası okunamıyor; Excel'de .xlsx olarak kaydedip ekleyin.",
        [".doc"] = "Eski Word dosyası okunamıyor; Word'de .docx olarak kaydedip ekleyin.",
        [".heic"] = "Bu resim biçimi okunamıyor; JPG ya da PNG olarak ekleyin.",
    };

    internal static AiChatFileType? Find(string fileName) => Types.GetValueOrDefault(Path.GetExtension(fileName));

    internal static string DescribeUnsupported(string fileName)
        => SaveAsHints.GetValueOrDefault(Path.GetExtension(fileName)) ?? $"Bu dosya türü eklenemez. Eklenebilenler: {AllowedTypesText}.";

    private static bool IsZip(byte[] content) => StartsWith(content, [0x50, 0x4B]);

    /// <summary>İkili dosyada sıfır baytı bulunur; UTF-16 metin baştaki işaretten tanınır.</summary>
    private static bool IsText(byte[] content)
        => StartsWith(content, [0xFF, 0xFE]) || StartsWith(content, [0xFE, 0xFF]) || !content.Take(4096).Contains((byte)0);

    private static bool StartsWith(byte[] content, ReadOnlySpan<byte> signature) => content.AsSpan().StartsWith(signature);
}
