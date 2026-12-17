using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Sohbetlerle karşılaştırılacak siparişlerin sırası (dbo.StorefrontOrderChecks). Siparişi bildiren istek (sitenin bildirimi,
/// ziyaretçinin tarayıcısı) beklemez; siparişi siteden arka plan işi okur.
/// </summary>
public sealed class StorefrontOrderCheckQueue(
    IStorefrontRepository<StorefrontOrderCheck> checkRepository,
    ILogger<StorefrontOrderCheckQueue> logger)
{
    /// <summary>Site siparişi bildirdiği anda henüz tamamlamamış olabilir; okumak için bu kadar beklenir.</summary>
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(2);

    /// <summary>Siparişi sıraya yazar; sıradaysa yeniden bakılacak saati öne alır ve eksik numaralarını tamamlar.</summary>
    public async Task EnqueueAsync(
        Guid companyId, Guid companyExtensionId, string orderNumber, string? externalOrderId, string? externalMemberId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var nextCheck = now + FirstCheckDelay;
        var updated = await checkRepository
            .GetWhere(c => c.CompanyExtensionId == companyExtensionId && c.OrderNumber == orderNumber, tracking: false)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.NextCheckDate, c => c.NextCheckDate < nextCheck ? c.NextCheckDate : nextCheck)
                .SetProperty(c => c.ExternalOrderId, c => c.ExternalOrderId ?? externalOrderId)
                .SetProperty(c => c.ExternalMemberId, c => c.ExternalMemberId ?? externalMemberId)
                .SetProperty(c => c.UpdatedDate, now), cancellationToken);
        if (updated > 0)
            return;

        var check = new StorefrontOrderCheck
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            CompanyExtensionId = companyExtensionId,
            OrderNumber = orderNumber,
            ExternalOrderId = externalOrderId,
            ExternalMemberId = externalMemberId,
            NextCheckDate = nextCheck,
            CreatedDate = now,
            UpdatedDate = now,
        };
        try
        {
            await checkRepository.AddAsync(check);
            await checkRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Aynı siparişin iki bildirimi aynı anda geldi; ilk satır geçerlidir. Kayıt bağlamda kalmasın: aynı istekteki
            // sonraki kaydı da düşürür.
            checkRepository.Remove(check);
            logger.LogInformation(ex, "Sipariş sohbetlerle karşılaştırılmak üzere zaten sıradaydı.");
        }
    }
}
