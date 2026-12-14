using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Sitedeki üyeyi tanıma aramalarının sırası. Aynı oturumun aynı numarası sırada ya da aranırken ikinci kez eklenmez
/// (ziyaretçi formu yeniden gönderebilir).
/// </summary>
public sealed class StorefrontMemberLookupQueue : IStorefrontMemberLookupQueue
{
    /// <summary>Sıra bu kadar dolduysa site cevap vermiyordur; yeni arama alınmaz, üye "Siparişi tamamla"da aranır.</summary>
    private const int Capacity = 500;

    private readonly Channel<StorefrontMemberLookup> _channel = Channel.CreateBounded<StorefrontMemberLookup>(Capacity);
    private readonly ConcurrentDictionary<(Guid SessionId, string Phone), TaskCompletionSource> _waiting = new();

    public void Enqueue(StorefrontMemberLookup lookup)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_waiting.TryAdd((lookup.SessionId, lookup.Phone), completion) && !_channel.Writer.TryWrite(lookup))
            Complete(lookup);
    }

    /// <inheritdoc />
    public async Task<bool> WaitAsync(Guid sessionId, string phone, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        if (!_waiting.TryGetValue((sessionId, phone), out var completion))
            return true;

        try
        {
            await completion.Task.WaitAsync(limit, cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public IAsyncEnumerable<StorefrontMemberLookup> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);

    /// <summary>Arama bitti (bulundu, bulunamadı ya da hata verdi); aynı oturum yeniden sıraya girebilir.</summary>
    public void Complete(StorefrontMemberLookup lookup)
    {
        if (_waiting.TryRemove((lookup.SessionId, lookup.Phone), out var completion))
            completion.TrySetResult();
    }
}
