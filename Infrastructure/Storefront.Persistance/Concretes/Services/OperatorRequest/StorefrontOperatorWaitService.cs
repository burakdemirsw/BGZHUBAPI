using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;

namespace Storefront.Persistance.Concretes.Services.OperatorRequest;

/// <inheritdoc />
public sealed class StorefrontOperatorWaitService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    ISubscriptionServiceGate subscriptionGate,
    StorefrontAssistantMessageWriter messageWriter) : IStorefrontOperatorWaitService
{
    private const int MaxPerRun = 100;
    /// <summary>Bu kadar gecikmiş mesaj (API ya da mod kapalıydı) artık yazılmaz; müşteriye günler sonra gitmesin.</summary>
    private static readonly TimeSpan MaxDelay = TimeSpan.FromHours(1);
    /// <summary>Müşteri o sırada asistanla yazışıyorsa araya girilmez, konuşma duraklayınca yazılır.</summary>
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMinutes(1);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiredBefore = now - MaxDelay;
        await sessionRepository
            .GetWhere(s => s.OperatorWaitMessageDate <= expiredBefore, tracking: false)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.OperatorWaitMessageDate, (DateTime?)null), cancellationToken);

        var quietSince = now - QuietPeriod;
        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        return await sessionRepository
            .GetWhere(s => s.OperatorWaitMessageDate <= now && s.OperatorRequestedDate != null && s.LastMessageDate <= quietSince
                && !s.IsBlocked && s.ExpireDate > now && !stopped.Contains(s.CompanyId)
                && s.Widget!.IsActive && s.Widget.IsOperatorRequestEnabled && s.Widget.IsOperatorWaitMessageEnabled, tracking: false)
            .OrderBy(s => s.OperatorWaitMessageDate)
            .Select(s => s.Id)
            .Take(MaxPerRun)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SendAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository
            .GetWhere(s => s.Id == sessionId)
            .Include(s => s.Widget)
            .FirstOrDefaultAsync(cancellationToken);
        if (session is not { OperatorRequestedDate: not null, OperatorWaitMessageDate: not null, Widget: { } widget })
            return false;

        // Mesaj ve "yazıldı" bilgisi birlikte kaydedilir; aynı talep için ikinci kez yazılmaz.
        session.OperatorWaitMessageDate = null;
        // Müşteri hâlâ cevap bekliyor: otomatik mesaj sohbetin panel listesindeki yerini ve özetini değiştirmez.
        await messageWriter.AddAsync(session, StorefrontOperatorWaitRules.GetMessage(widget), [], isDelivered: false, updatesSummary: false,
            footer: widget.MessageFooter);
        return true;
    }
}
