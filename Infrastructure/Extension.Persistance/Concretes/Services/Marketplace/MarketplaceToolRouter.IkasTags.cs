using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// ikas sipariş etiketleri (panelde siparişe eklenen "Değişim", "Erp Aktarıldı"…). Siparişte yalnız kimlikleri gelir; AI Sohbet
/// etiketin adını görür ve kullanıcının söylediği adla süzer (2026-12-19'a kadar etiket hiç okunmuyordu, "değişim etiketli
/// sipariş" serbest metinle aranıp 0 bulunuyordu).
/// </summary>
public partial class MarketplaceToolRouter
{
    /// <summary>Etiket listesi okunamazsa <c>null</c>: siparişler etiketsiz gösterilir, etiketle süzme hata döner.</summary>
    private async Task<IkasOrderTagNames?> TryGetIkasOrderTagsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        try
        {
            return new IkasOrderTagNames(await _ikasService.GetOrderTagsAsync(companyId, cancellationToken));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Kullanıcının söylediği etiket adlarını kimliğe çevirir; bilinmeyen ad varsa modele mağazanın etiketlerini söyler.</summary>
    private static (List<string>? TagIds, string? Error) ResolveIkasOrderTagFilter(IkasOrderTagNames? tags, IReadOnlyList<string> names)
    {
        if (tags is null)
            return (null, "ikas'ın sipariş etiketleri okunamadı; etiketle süzülemiyor.");

        var (ids, unknown) = tags.Resolve(names);
        if (unknown.Count == 0)
            return (ids, null);

        var known = tags.AllNames.Take(IkasOrderTagNames.MaxListedNames).ToList();
        return (null, known.Count == 0
            ? $"ikas mağazasında sipariş etiketi yok; aranan etiket: {string.Join(", ", unknown)}."
            : $"ikas'ta bu adla sipariş etiketi yok: {string.Join(", ", unknown)}. Mağazanın sipariş etiketleri: "
                + $"{string.Join(", ", known)}. Kullanıcının kastettiği etiket bunlardan biriyse onunla yeniden dene, emin değilsen sor.");
    }

    private sealed class IkasOrderTagNames
    {
        public const int MaxListedNames = 100;

        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        private readonly Dictionary<string, string> _namesById;

        public IkasOrderTagNames(IEnumerable<IkasOrderTagResponse> tags)
        {
            _namesById = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var tag in tags)
                _namesById.TryAdd(tag.Id, tag.Name);
        }

        public IEnumerable<string> AllNames => _namesById.Values.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Create(Turkish, true));

        /// <summary>Siparişin etiket adları; listede olmayan (silinmiş) etiket atlanır, aynı adlı iki etiket bir kez yazılır.</summary>
        public List<string> NamesOf(IEnumerable<string>? tagIds)
            => (tagIds ?? [])
                .Select(id => _namesById.GetValueOrDefault(id))
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        /// <summary>Ad büyük / küçük harf (Türkçe) ve baştaki / sondaki boşluk farkı gözetmeden eşleşir; aynı adlı bütün etiketler alınır.</summary>
        public (List<string> Ids, List<string> Unknown) Resolve(IEnumerable<string> names)
        {
            var ids = new List<string>();
            var unknown = new List<string>();
            foreach (var name in names.Select(name => name?.Trim()).Where(name => !string.IsNullOrEmpty(name)).Distinct())
            {
                var key = Normalize(name!);
                var matches = _namesById.Where(tag => Normalize(tag.Value) == key).Select(tag => tag.Key).ToList();
                if (matches.Count == 0)
                    unknown.Add(name!);
                ids.AddRange(matches);
            }

            return (ids.Distinct(StringComparer.Ordinal).ToList(), unknown);
        }

        private static string Normalize(string value) => value.Trim().ToLower(Turkish);
    }
}
