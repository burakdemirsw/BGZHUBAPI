using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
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
    private readonly ConcurrentDictionary<(Guid SessionId, string Phone), byte> _waiting = new();

    public void Enqueue(StorefrontMemberLookup lookup)
    {
        var key = (lookup.SessionId, lookup.Phone);
        if (_waiting.TryAdd(key, 0) && !_channel.Writer.TryWrite(lookup))
            _waiting.TryRemove(key, out _);
    }

    public IAsyncEnumerable<StorefrontMemberLookup> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);

    /// <summary>Arama bitti (bulundu, bulunamadı ya da hata verdi); aynı oturum yeniden sıraya girebilir.</summary>
    public void Complete(StorefrontMemberLookup lookup) => _waiting.TryRemove((lookup.SessionId, lookup.Phone), out _);
}
