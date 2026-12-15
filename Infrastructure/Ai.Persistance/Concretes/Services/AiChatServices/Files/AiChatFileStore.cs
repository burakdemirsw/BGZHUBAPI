#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Domain.Entities;
using Application.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>Sohbete eklenmiş dosyanın içeriği. Çıkarılan metin kısa süre bellekte tutulur: bir soruda dosya defalarca okunur.</summary>
internal sealed class AiChatFileStore(IFileUploadService fileUploadService, IMemoryCache cache, ILogger<AiChatFileStore> logger)
{
    private static readonly TimeSpan TextCacheDuration = TimeSpan.FromMinutes(30);

    /// <summary>Dosyanın baytları; dosya bulunamaz ya da okunamazsa null.</summary>
    public async Task<byte[]?> GetBytesAsync(AiChatAttachment file, CancellationToken cancellationToken)
    {
        try
        {
            return await fileUploadService.ReadFileAsync(file.FileId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sohbete eklenen dosya okunamadı. AttachmentId={AttachmentId}", file.Id);
            return null;
        }
    }

    /// <summary>Dosyanın metni; resimde ve okunamayan dosyada null.</summary>
    public async Task<AiChatFileText?> GetTextAsync(AiChatAttachment file, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(ToKey(file.Id), out AiChatFileText? cached))
            return cached;
        if (AiChatFileTypes.Find(file.FileName)?.Read is not { } read || await GetBytesAsync(file, cancellationToken) is not { } content)
            return null;

        try
        {
            var text = read(content);
            Remember(file.Id, text);
            return text;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sohbete eklenen dosyanın metni çıkarılamadı. AttachmentId={AttachmentId}", file.Id);
            return null;
        }
    }

    public void Remember(Guid attachmentId, AiChatFileText text)
        => cache.Set(ToKey(attachmentId), text, new MemoryCacheEntryOptions { SlidingExpiration = TextCacheDuration });

    private static string ToKey(Guid attachmentId) => $"aichat:file:{attachmentId}";
}
