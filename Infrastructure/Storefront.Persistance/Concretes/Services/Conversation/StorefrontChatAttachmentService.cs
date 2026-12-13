using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed class StorefrontChatAttachmentService(
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontChatAttachmentService> logger) : IStorefrontChatAttachmentService
{
    private const int BytesPerMegabyte = 1024 * 1024;
    private const int MaxFileNameLength = 120;
    private const int MaxStoredNameLength = 60;
    private const int HeaderLength = 512;
    private const string AllowedTypesText = "fotoğraf (JPG, PNG, WebP), video (MP4, MOV, WebM), PDF, Word, Excel, PowerPoint, TXT, CSV";

    private readonly StorefrontChatOptions _options = options.Value;

    /// <summary>İzinli tür: sohbetteki görünümü, içerik tipi ve dosyanın gerçekten o tür olup olmadığı.</summary>
    private sealed record FileType(string Kind, string ContentType, Func<byte[], bool> MatchesHeader);

    private static readonly FileType OfficeZip = new(StorefrontCodes.AttachmentKinds.Document, "application/octet-stream", h => StartsWith(h, 0x50, 0x4B));
    private static readonly FileType OfficeLegacy = new(StorefrontCodes.AttachmentKinds.Document, "application/octet-stream", h => StartsWith(h, 0xD0, 0xCF, 0x11, 0xE0));
    private static readonly FileType Image = new(StorefrontCodes.AttachmentKinds.Image, "image/jpeg", _ => true);
    private static readonly FileType Text = new(StorefrontCodes.AttachmentKinds.Document, "text/plain", h => !h.Contains((byte)0));

    private static readonly IReadOnlyDictionary<string, FileType> AllowedTypes = new Dictionary<string, FileType>(StringComparer.OrdinalIgnoreCase)
    {
        // Fotoğrafı IImageNormalizer doğrular ve JPEG'e çevirir
        [".jpg"] = Image,
        [".jpeg"] = Image,
        [".png"] = Image,
        [".webp"] = Image,
        [".mp4"] = new(StorefrontCodes.AttachmentKinds.Video, "video/mp4", IsIsoMedia),
        [".mov"] = new(StorefrontCodes.AttachmentKinds.Video, "video/quicktime", IsIsoMedia),
        [".webm"] = new(StorefrontCodes.AttachmentKinds.Video, "video/webm", h => StartsWith(h, 0x1A, 0x45, 0xDF, 0xA3)),
        [".pdf"] = new(StorefrontCodes.AttachmentKinds.Document, "application/pdf", h => StartsWith(h, 0x25, 0x50, 0x44, 0x46)),
        [".docx"] = OfficeZip,
        [".xlsx"] = OfficeZip,
        [".pptx"] = OfficeZip,
        [".doc"] = OfficeLegacy,
        [".xls"] = OfficeLegacy,
        [".ppt"] = OfficeLegacy,
        [".txt"] = Text,
        [".csv"] = Text with { ContentType = "text/csv" },
    };

    /// <inheritdoc />
    public async Task<StorefrontAttachmentCard> StoreAsync(Guid companyId, Guid sessionId, StorefrontAttachmentFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
            throw StorefrontErrors.AttachmentRequired;
        if (file.Length > _options.MaxAttachmentBytes)
            throw StorefrontErrors.AttachmentTooLarge(_options.MaxAttachmentBytes / BytesPerMegabyte);

        var fileName = CleanName(file.FileName);
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(extension, out var type) || !type.MatchesHeader(await ReadHeaderAsync(file.Content, cancellationToken)))
            throw StorefrontErrors.AttachmentTypeInvalid(AllowedTypesText);

        if (type.Kind != StorefrontCodes.AttachmentKinds.Image)
            return await UploadAsync(companyId, sessionId, file.Content, file.Length, fileName, extension, type, cancellationToken);

        using var buffer = new MemoryStream();
        await file.Content.CopyToAsync(buffer, cancellationToken);
        var jpeg = imageNormalizer.ToJpeg(buffer.ToArray(), _options.AttachmentImageMaxDimension)
            ?? throw StorefrontErrors.AttachmentTypeInvalid(AllowedTypesText);
        using var image = new MemoryStream(jpeg, writable: false);
        return await UploadAsync(companyId, sessionId, image, jpeg.Length, Path.ChangeExtension(fileName, ".jpg"), ".jpg", type, cancellationToken);
    }

    private async Task<StorefrontAttachmentCard> UploadAsync(
        Guid companyId, Guid sessionId, Stream content, long length, string fileName, string extension, FileType type, CancellationToken cancellationToken)
    {
        var result = await fileUploadService.UploadFileAsync(
            content, StoredName(fileName) + extension, type.ContentType, companyId, FileUploadCategory.Conversation, sessionId, cancellationToken);
        if (result.Success && !string.IsNullOrWhiteSpace(result.Url))
            return new StorefrontAttachmentCard(type.Kind, result.Url, fileName, length);

        logger.LogWarning("Sohbet dosyası saklanamadı. Session={SessionId}, Error={Error}", sessionId, result.Error);
        throw StorefrontErrors.AttachmentStoreFailed;
    }

    private static async Task<byte[]> ReadHeaderAsync(Stream content, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderLength];
        var read = await content.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;
        return header[..read];
    }

    /// <summary>Ekranda görünen ad: klasör yolu ve denetim karakterleri atılır, uzunsa uzantısı korunarak kısaltılır.</summary>
    private static string CleanName(string? value)
    {
        var name = (value ?? string.Empty).Replace('\\', '/');
        name = new string(name[(name.LastIndexOf('/') + 1)..].Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length <= MaxFileNameLength)
            return name;

        var extension = Path.GetExtension(name);
        return extension.Length >= MaxFileNameLength ? name[..MaxFileNameLength] : name[..(MaxFileNameLength - extension.Length)] + extension;
    }

    /// <summary>Diskteki ad: yalnız harf, rakam, tire ve alt çizgi (adres ve dosya sistemi için güvenli).</summary>
    private static string StoredName(string fileName)
    {
        var name = new string(Path.GetFileNameWithoutExtension(fileName)
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-')
            .Take(MaxStoredNameLength)
            .ToArray()).Trim('-');
        return name.Length == 0 ? "dosya" : name;
    }

    private static bool StartsWith(byte[] header, params byte[] signature) => header.AsSpan().StartsWith(signature);

    /// <summary>MP4 / MOV: ilk kutunun türü (4. bayttan sonra) "ftyp"; eski MOV'da moov / mdat / wide / free olabilir.</summary>
    private static bool IsIsoMedia(byte[] header)
        => header.Length >= 8 && System.Text.Encoding.ASCII.GetString(header, 4, 4) is "ftyp" or "moov" or "mdat" or "wide" or "free";
}
