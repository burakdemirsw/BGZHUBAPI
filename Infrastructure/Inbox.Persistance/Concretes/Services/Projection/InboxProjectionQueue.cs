using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Extension.Application.Services.MarketplaceQuestions;
using Inbox.Application.Services;
using Inbox.Domain.Constants;

namespace Inbox.Persistance.Concretes.Services.Projection;

/// <summary>
/// Bellekteki sıra. Dolarsa en eski kayıt düşer: düşen kaydı eşitleme işi yakalar, kaynağın işi beklemez.
/// </summary>
public sealed class InboxProjectionQueue : IInboxProjectionQueue
{
    private const int Capacity = 5000;

    private readonly Channel<InboxQueueItem> _channel = Channel.CreateBounded<InboxQueueItem>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest });

    /// <inheritdoc />
    public void Enqueue(string sourceCode, Guid sourceId) => _channel.Writer.TryWrite(new InboxQueueItem(sourceCode, sourceId));

    /// <inheritdoc />
    public void EnqueueTyping(Guid companyId, Guid conversationId)
        => _channel.Writer.TryWrite(new InboxQueueItem(InboxCodes.Sources.StorefrontChat, conversationId, companyId));

    /// <inheritdoc />
    public IAsyncEnumerable<InboxQueueItem> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>Pazaryeri sorularındaki değişikliği Mesaj Merkezi'nin sırasına yazar.</summary>
public sealed class MarketplaceQuestionInboxListener(IInboxProjectionQueue queue) : IMarketplaceQuestionChangeListener
{
    /// <inheritdoc />
    public void OnQuestionsChanged(IReadOnlyCollection<Guid> questionIds)
    {
        foreach (var id in questionIds)
            queue.Enqueue(InboxCodes.Sources.MarketplaceQuestion, id);
    }
}
