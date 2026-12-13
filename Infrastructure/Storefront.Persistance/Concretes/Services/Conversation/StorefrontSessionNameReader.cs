using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Order;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <summary>Sohbete bağlı kayıtları listeleyen ekranlarda (Haber Bekleyenler, SMS Raporu) müşterinin adı.</summary>
public class StorefrontSessionNameReader(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    StorefrontOrderPanelReader orderReader)
{
    /// <summary>Sohbet → müşterinin adı; sipariş bilgisi girilmediyse sohbet başında yazılan ad.</summary>
    public async Task<Dictionary<Guid, string?>> GetNamesAsync(IEnumerable<Guid> sessionIds, CancellationToken cancellationToken)
    {
        var ids = sessionIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var sessions = await sessionRepository
            .GetWhere(s => ids.Contains(s.Id), tracking: false)
            .Select(s => new { s.Id, s.CustomerId, s.VisitorName })
            .ToListAsync(cancellationToken);
        var contacts = await orderReader.GetContactsAsync(sessions.Select(s => s.CustomerId).OfType<Guid>(), cancellationToken);
        return sessions.ToDictionary(
            s => s.Id,
            s => (s.CustomerId is { } customerId ? contacts.GetValueOrDefault(customerId)?.FullName : null) ?? s.VisitorName);
    }
}
