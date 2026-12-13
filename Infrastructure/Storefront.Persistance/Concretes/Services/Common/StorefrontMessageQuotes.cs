using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Mesajların alıntıları (alıntılanan mesajın kısa hâli). Panel ve widget aynı alıntıyı gösterir.</summary>
internal static class StorefrontMessageQuotes
{
    public static readonly IReadOnlyDictionary<Guid, StorefrontMessageQuote> None = new Dictionary<Guid, StorefrontMessageQuote>();

    /// <summary>Mesajların alıntıladığı mesajlar, alıntılanan mesajın kimliğiyle; hiçbiri alıntılamıyorsa sorgu gitmez.</summary>
    public static async Task<IReadOnlyDictionary<Guid, StorefrontMessageQuote>> LoadAsync(
        IStorefrontRepository<StorefrontChatMessage> messageRepository,
        Guid sessionId,
        IReadOnlyCollection<StorefrontChatMessage> messages,
        CancellationToken cancellationToken)
    {
        var ids = messages.Where(m => m.ReplyToMessageId != null).Select(m => m.ReplyToMessageId!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return None;

        // Yalnız aynı sohbetin mesajı alıntılanabilir
        var quoted = await messageRepository
            .GetWhere(m => m.SessionId == sessionId && ids.Contains(m.Id), tracking: false)
            .ToListAsync(cancellationToken);
        return quoted.ToDictionary(m => m.Id, Create);
    }

    public static StorefrontMessageQuote Create(StorefrontChatMessage message) => new(
        message.Id,
        StorefrontConversationRules.RoleName(message.RoleCode),
        StorefrontConversationRules.Preview(message.Content, message.CardsJson));

    /// <summary>Mesajın alıntısı; alıntılamıyorsa null, alıntılanan silindiyse içi boş alıntı.</summary>
    public static StorefrontMessageQuote? Find(StorefrontChatMessage message, IReadOnlyDictionary<Guid, StorefrontMessageQuote> quotes)
        => message.ReplyToMessageId is not { } id
            ? null
            : quotes.TryGetValue(id, out var quote) ? quote : new StorefrontMessageQuote(id, null, null);
}
