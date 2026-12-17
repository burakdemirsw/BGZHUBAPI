using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <inheritdoc />
public sealed class StorefrontFileGuardService(
    IStorefrontBlockedPhoneService blockedPhoneService,
    ILogger<StorefrontFileGuardService> logger) : IStorefrontFileGuardService
{
    private const int MaxFileNameLength = 120;
    private const string BlockNote = "Sohbete resim ve PDF dışında dosya gönderdi";

    /// <inheritdoc />
    public async Task<bool> BlockIfNotAllowedAsync(StorefrontChatSession session, string? base64, string? fileName, CancellationToken cancellationToken = default)
    {
        var head = StorefrontBase64.DecodeHead(base64, StorefrontFileSignature.Length);
        if (head is null || StorefrontFileSignature.IsImage(head) || StorefrontFileSignature.IsPdf(head))
            return false;

        var name = CleanFileName(fileName);
        // Ziyaretçi sayfayı hemen kapatsa da engel yazılır.
        await blockedPhoneService.BlockSessionAsync(session, name.Length > 0 ? $"{BlockNote}: {name}" : BlockNote, CancellationToken.None);
        logger.LogInformation("Sohbete resim ve PDF dışında dosya gönderen ziyaretçi engellendi. Session={SessionId}", session.Id);
        return true;
    }

    /// <summary>Panelde neden olarak görünen dosya adı; uzunsa uzantısı görünsün diye başı kısaltılır.</summary>
    private static string CleanFileName(string? fileName)
    {
        var name = new string((fileName ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        return name.Length > MaxFileNameLength ? $"…{name[^MaxFileNameLength..]}" : name;
    }
}
