using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>Nebim prosedürleri kurulacak şirketler; <see cref="NebimProcedureSetupWorker"/> sırayla işler.</summary>
public sealed class NebimProcedureSetupQueue(IHostEnvironment environment)
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });
    private readonly ConcurrentDictionary<Guid, byte> _running = new();

    /// <summary>
    /// Geliştirme ortamında kurulum kendiliğinden başlamaz: yerel API canlı şirketlerle aynı veritabanını kullanır, bitmemiş
    /// prosedür müşterinin Nebim'ine gitmesin. Ekrandaki düğme her ortamda çalışır.
    /// </summary>
    public bool IsAutomatic { get; } = !environment.IsDevelopment();

    /// <summary>Şirket sırada ya da kurulumu sürüyor.</summary>
    public bool IsRunning(Guid companyId) => _running.ContainsKey(companyId);

    /// <summary>Şirketi sıraya alır; zaten sıradaysa ikinci kez alınmaz.</summary>
    public void Enqueue(Guid companyId)
    {
        if (_running.TryAdd(companyId, 0))
            _channel.Writer.TryWrite(companyId);
    }

    public void EnqueueAutomatic(Guid companyId)
    {
        if (IsAutomatic)
            Enqueue(companyId);
    }

    internal void Complete(Guid companyId) => _running.TryRemove(companyId, out _);

    internal IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}
