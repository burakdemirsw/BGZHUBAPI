using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Ürün bildirimlerinin sırası. Site bir ürün için art arda bildirim gönderebilir (her varyant ayrı): aynı ürün sırada bir kez
/// durur ve kısa bir gecikmeyle işlenir. Bir sitenin sırası çok uzarsa (toplu fiyat / stok güncellemesi) ürünler tek tek
/// okunmaz, o site için tam tarama istenir.
/// </summary>
public sealed class StorefrontProductNoticeQueue : IStorefrontProductNoticeQueue
{
    /// <summary>Sırada bir site için bundan çok ürün birikirse tam tarama istenir (tam tarama sayfa başına 100 ürün okur).</summary>
    public const int MaxPerExtension = 300;

    private const int MaxAttempts = 3;
    private static readonly TimeSpan ProcessDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(2);

    /// <summary>Toplu güncelleme sürerken tam tarama art arda çalışmasın.</summary>
    private static readonly TimeSpan FullScanInterval = TimeSpan.FromHours(1);

    private readonly object _lock = new();
    private readonly Dictionary<StorefrontProductNotice, Entry> _entries = [];
    private readonly Dictionary<Guid, StorefrontCatalogTarget> _fullScans = [];
    private readonly Dictionary<Guid, DateTime> _lastFullScans = [];

    public void Enqueue(StorefrontProductNotice notice) => Add(notice, 0, DateTime.UtcNow + ProcessDelay);

    /// <summary>Zamanı gelen bildirimleri sıradan çıkarır; işlenirken gelen yeni bildirim sıraya yeniden girer.</summary>
    public IReadOnlyList<StorefrontProductNoticeWork> TakeDue(DateTime now, int limit)
    {
        lock (_lock)
        {
            var due = _entries
                .Where(e => e.Value.DueAt <= now)
                .OrderBy(e => e.Value.DueAt)
                .Take(limit)
                .Select(e => new StorefrontProductNoticeWork(e.Key, e.Value.Attempt))
                .ToList();
            foreach (var work in due)
                _entries.Remove(work.Notice);
            return due;
        }
    }

    /// <summary>İşlenemeyen bildirimi yeniden sıraya alır; deneme hakkı bittiyse false (gece taraması tamamlar).</summary>
    public bool Retry(StorefrontProductNoticeWork work, DateTime now)
    {
        var attempt = work.Attempt + 1;
        if (attempt >= MaxAttempts)
            return false;

        Add(work.Notice, attempt, now + RetryDelay * attempt);
        return true;
    }

    /// <summary>Tam taraması istenecek siteler. Buradan çıkan sitenin yeni bildirimleri yeniden sıraya girer.</summary>
    public IReadOnlyList<StorefrontCatalogTarget> TakeFullScans(DateTime now)
    {
        lock (_lock)
        {
            var targets = _fullScans.Values
                .Where(t => !_lastFullScans.TryGetValue(t.CompanyExtensionId, out var last) || last + FullScanInterval <= now)
                .ToList();
            foreach (var target in targets)
            {
                _fullScans.Remove(target.CompanyExtensionId);
                _lastFullScans[target.CompanyExtensionId] = now;
            }
            return targets;
        }
    }

    /// <summary>Tam tarama istenemedi; sonraki turda yeniden denenir.</summary>
    public void RetryFullScan(StorefrontCatalogTarget target)
    {
        lock (_lock)
        {
            _lastFullScans.Remove(target.CompanyExtensionId);
            _fullScans[target.CompanyExtensionId] = target;
        }
    }

    private void Add(StorefrontProductNotice notice, int attempt, DateTime dueAt)
    {
        var target = notice.Target;
        lock (_lock)
        {
            // Tam tarama bekleyen sitenin bütün ürünleri o taramada okunacak. Sıradaki ürünün zamanı ötelenmez: sürekli
            // bildirim gelen ürün de işlenir.
            if (_fullScans.ContainsKey(target.CompanyExtensionId) || _entries.ContainsKey(notice))
                return;

            var waiting = _entries.Keys.Where(n => n.Target.CompanyExtensionId == target.CompanyExtensionId).ToList();
            if (waiting.Count < MaxPerExtension)
            {
                _entries[notice] = new Entry(dueAt, attempt);
                return;
            }

            foreach (var item in waiting)
                _entries.Remove(item);
            _fullScans[target.CompanyExtensionId] = target;
        }
    }

    private readonly record struct Entry(DateTime DueAt, int Attempt);
}
