#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <inheritdoc />
internal sealed class AiChatAttachmentService(
    IAiChatAttachmentRepository repository,
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    AiChatFileStore fileStore,
    ILogger<AiChatAttachmentService> logger) : IAiChatAttachmentService
{
    private const int BytesPerMegabyte = 1024 * 1024;
    private const int MaxFilesPerQuestion = 5;
    private const int MaxFileNameLength = 120;
    private const int MaxStoredNameLength = 60;
    private const int ImageMaxDimension = 1568;
    private const int MaxExpiredPerUpload = 20;

    // Gönderilmeyen ek bu süreden sonra temizlenir
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromHours(24);

    /// <inheritdoc />
    public async Task<AiChatAttachmentResponse> UploadAsync(Guid companyId, Guid userId, AiChatUploadFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var fileName = CleanName(file.FileName);
        var type = AiChatFileTypes.Find(fileName) ?? throw AppErrors.AiChatAttachmentInvalid(AiChatFileTypes.DescribeUnsupported(fileName));
        if (file.Length <= 0)
            throw AppErrors.AiChatAttachmentInvalid("Dosya boş.");
        if (file.Length > type.MaxBytes)
            throw AppErrors.AiChatAttachmentInvalid($"Dosya çok büyük; {type.Label} dosyası en fazla {type.MaxBytes / BytesPerMegabyte} MB olabilir.");

        var content = await ReadAllAsync(file.Content, cancellationToken);
        if (!type.MatchesHeader(content))
            throw AppErrors.AiChatAttachmentInvalid($"Dosyanın içeriği uzantısıyla uyuşmuyor. Eklenebilenler: {AiChatFileTypes.AllowedTypesText}.");

        var text = type.Read is { } read ? ReadText(read, content, fileName) : null;
        EnsureReadable(type, text, content.Length);
        if (type.Kind == AiChatFileKinds.Image)
            content = imageNormalizer.ToJpeg(content, ImageMaxDimension) ?? throw AppErrors.AiChatAttachmentInvalid("Resim okunamadı; JPG, PNG ya da WebP ekleyin.");

        await DeleteExpiredAsync(userId, cancellationToken);
        return AiChatAttachmentMapper.ToResponse(await SaveAsync(companyId, userId, fileName, type, content, text, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<AiChatAttachment> AddPreparedAsync(Guid companyId, Guid userId, string fileName, byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var name = CleanName(fileName);
        if (AiChatFileTypes.Find(name) is not { Read: { } read } type)
            throw AppErrors.AiChatAttachmentInvalid("Bu dosya türü sohbette verilemez; Excel, CSV, Word, PDF ya da metin olmalı.");
        if (content.Length == 0 || !type.MatchesHeader(content))
            throw AppErrors.AiChatAttachmentInvalid("Dosya boş ya da bozuk.");

        return await SaveAsync(companyId, userId, name, type, content, TryReadText(type, read, content), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AiChatAttachmentFile> DownloadAsync(Guid companyId, Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var attachment = await repository
            .GetWhere(a => a.Id == attachmentId && a.CompanyId == companyId && a.MessageId != null, tracking: false)
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.AiChatAttachmentMissing;
        return await ReadFileAsync(attachment, cancellationToken) ?? throw AppErrors.AiChatAttachmentMissing;
    }

    /// <inheritdoc />
    public async Task<List<AiChatAttachmentFile>> GetFilesAsync(Guid companyId, Guid messageId, CancellationToken cancellationToken = default)
    {
        var attachments = await repository
            .GetWhere(a => a.MessageId == messageId && a.CompanyId == companyId, tracking: false)
            .OrderBy(a => a.CreatedDate)
            .ToListAsync(cancellationToken);

        var files = new List<AiChatAttachmentFile>();
        foreach (var attachment in attachments)
        {
            if (await ReadFileAsync(attachment, cancellationToken) is { } file)
                files.Add(file);
        }
        return files;
    }

    /// <inheritdoc />
    public async Task DeletePendingAsync(Guid userId, Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var attachment = await repository
            .GetWhere(a => a.Id == attachmentId && a.UserId == userId && a.MessageId == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (attachment is not null)
            await DeleteAsync([attachment], cancellationToken);
    }

    /// <inheritdoc />
    public async Task EnsurePendingAsync(Guid userId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachmentIds);

        var ids = attachmentIds.Distinct().ToList();
        if (ids.Count == 0)
            return;
        if (ids.Count > MaxFilesPerQuestion)
            throw AppErrors.AiChatAttachmentInvalid($"Bir soruya en fazla {MaxFilesPerQuestion} dosya eklenebilir.");

        var foundCount = await repository
            .GetWhere(a => ids.Contains(a.Id) && a.UserId == userId && a.MessageId == null, tracking: false)
            .CountAsync(cancellationToken);
        if (foundCount != ids.Count)
            throw AppErrors.AiChatAttachmentNotFound;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, List<AiChatAttachmentResponse>>> GetByConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var attachments = await repository
            .GetWhere(a => a.ConversationId == conversationId && a.MessageId != null, tracking: false)
            .OrderBy(a => a.UpdatedDate).ThenBy(a => a.CreatedDate)
            .ToListAsync(cancellationToken);
        return attachments
            .GroupBy(a => a.MessageId!.Value)
            .ToDictionary(group => group.Key, group => group.Select(AiChatAttachmentMapper.ToResponse).ToList());
    }

    /// <inheritdoc />
    public async Task LinkAsync(Guid userId, Guid conversationId, Guid messageId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachmentIds);
        if (attachmentIds.Count == 0)
            return;

        // Dosyanın sohbetteki numarası bu tarihe göredir
        var linkedDate = DateTime.UtcNow;
        await repository
            .GetWhere(a => attachmentIds.Contains(a.Id) && a.UserId == userId && a.MessageId == null)
            .ExecuteUpdateAsync(set => set
                .SetProperty(a => a.ConversationId, conversationId)
                .SetProperty(a => a.MessageId, messageId)
                .SetProperty(a => a.UpdatedDate, linkedDate), cancellationToken);
    }

    /// <summary>Metni çıkarır. Bozuk ya da şifreli dosyada kütüphaneler çok farklı hatalar atar; kullanıcı için hepsi aynıdır.</summary>
    private AiChatFileText ReadText(Func<byte[], AiChatFileText> read, byte[] content, string fileName)
    {
        try
        {
            return read(content);
        }
        catch (Exception ex)
        {
            logger.LogInformation(ex, "Sohbete eklenen dosya okunamadı. Extension={Extension}, Length={Length}", Path.GetExtension(fileName), content.Length);
            throw AppErrors.AiChatAttachmentInvalid("Dosya okunamadı; bozuk ya da şifreli olabilir.");
        }
    }

    /// <summary>
    /// Hazırlanan dosyanın metni. Okunamayan ya da sohbete eklenebilecek boyutu aşan dosya yine kullanıcıya verilir, yalnız sohbette
    /// içinden okunamaz.
    /// </summary>
    private AiChatFileText? TryReadText(AiChatFileType type, Func<byte[], AiChatFileText> read, byte[] content)
    {
        if (content.Length > type.MaxBytes)
            return null;

        try
        {
            return read(content);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Hazırlanan dosyanın metni okunamadı. Kind={Kind}, Length={Length}", type.Kind, content.Length);
            return null;
        }
    }

    private async Task<AiChatAttachmentFile?> ReadFileAsync(AiChatAttachment attachment, CancellationToken cancellationToken)
        => await fileStore.GetBytesAsync(attachment, cancellationToken) is { } content
            ? new AiChatAttachmentFile(attachment.FileName, attachment.ContentType, content)
            : null;

    /// <summary>Metni olmayan dosyadan AI bir şey okuyamaz; yalnız kısa taranmış PDF görüntü olarak verilebilir.</summary>
    private static void EnsureReadable(AiChatFileType type, AiChatFileText? text, int fileSize)
    {
        if (text is not { Lines.Count: 0 })
            return;
        if (type.Kind != AiChatFileKinds.Pdf)
            throw AppErrors.AiChatAttachmentInvalid("Dosyanın içi boş.");
        if (!AiChatFileLimits.CanSendAsDocument(fileSize, text.PageCount ?? 0, hasText: false))
            throw AppErrors.AiChatAttachmentInvalid(
                $"Bu PDF taranmış, metni okunamıyor. Taranmış PDF en fazla {AiChatFileLimits.MaxScannedPages} sayfa ve {AiChatFileLimits.MaxDocumentBytes / BytesPerMegabyte} MB olabilir.");
    }

    /// <summary>Dosyayı saklar ve kaydeder; mesaja henüz bağlanmaz.</summary>
    private async Task<AiChatAttachment> SaveAsync(
        Guid companyId, Guid userId, string fileName, AiChatFileType type, byte[] content, AiChatFileText? text, CancellationToken cancellationToken)
    {
        var attachment = await StoreAsync(companyId, userId, fileName, type, content, cancellationToken);
        attachment.PageCount = text?.PageCount;
        attachment.LineCount = text?.Lines.Count ?? 0;

        await repository.AddAsync(attachment);
        await repository.SaveChangesAsync();
        if (text is not null)
            fileStore.Remember(attachment.Id, text);
        return attachment;
    }

    private async Task<AiChatAttachment> StoreAsync(
        Guid companyId, Guid userId, string fileName, AiChatFileType type, byte[] content, CancellationToken cancellationToken)
    {
        var storedName = StoredName(fileName) + (type.Kind == AiChatFileKinds.Image ? ".jpg" : Path.GetExtension(fileName).ToLowerInvariant());
        using var stream = new MemoryStream(content, writable: false);
        var result = await fileUploadService.UploadFileAsync(
            stream, storedName, type.ContentType, companyId, FileUploadCategory.Conversation, userId, cancellationToken);
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileId) || string.IsNullOrWhiteSpace(result.Url))
        {
            logger.LogWarning("Sohbet dosyası saklanamadı. CompanyId={CompanyId}, Error={Error}", companyId, result.Error);
            throw AppErrors.AiChatAttachmentStoreFailed;
        }

        return new AiChatAttachment
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            UserId = userId,
            FileName = fileName,
            ContentType = type.ContentType,
            Kind = type.Kind,
            FileSize = content.Length,
            FileId = result.FileId,
            Url = result.Url,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };
    }

    /// <summary>Kullanıcının yükleyip göndermediği eski ekler.</summary>
    private async Task DeleteExpiredAsync(Guid userId, CancellationToken cancellationToken)
    {
        var expiredBefore = DateTime.UtcNow - PendingLifetime;
        var expired = await repository
            .GetWhere(a => a.UserId == userId && a.MessageId == null && a.CreatedDate < expiredBefore)
            .OrderBy(a => a.CreatedDate)
            .Take(MaxExpiredPerUpload)
            .ToListAsync(cancellationToken);
        await DeleteAsync(expired, cancellationToken);
    }

    private async Task DeleteAsync(List<AiChatAttachment> attachments, CancellationToken cancellationToken)
    {
        if (attachments.Count == 0)
            return;

        repository.RemoveRange(attachments);
        await repository.SaveChangesAsync();
        foreach (var attachment in attachments)
        {
            try
            {
                await fileUploadService.DeleteFileAsync(attachment.FileId, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Gönderilmeyen sohbet dosyası silinemedi. AttachmentId={AttachmentId}", attachment.Id);
            }
        }
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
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

    /// <summary>Saklanan ad: yalnız harf, rakam, tire ve alt çizgi (adres ve dosya sistemi için güvenli).</summary>
    private static string StoredName(string fileName)
    {
        var name = new string(Path.GetFileNameWithoutExtension(fileName)
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-')
            .Take(MaxStoredNameLength)
            .ToArray()).Trim('-');
        return name.Length == 0 ? "dosya" : name;
    }
}
