#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Application.DTOs.ExchangeRate;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Döviz kurlarını TCMB bülteninden (kurlar/today.xml, geçmiş günler kurlar/yyyyMM/ddMMyyyy.xml) çeker ve
    /// dbo.ExchangeRates'e yerel para (<see cref="CurrencyCodes.LocalCurrencyCode"/>, "TRY") karşılığı olarak yazar.
    /// Aynı bülten tek satırdır; tekrar çekilince değerleri güncellenir.
    /// </summary>
    public class ExchangeRateService : IExchangeRateService
    {
        // Tatil / hafta sonunda bülten yayımlanmaz: bir gün için en fazla bu kadar geriye gidilir
        private const int MaxDaysBack = 7;
        private static readonly TimeSpan LatestCacheDuration = TimeSpan.FromMinutes(10);

        // TCMB kurları TL karşılığıdır
        private const string LocalCurrency = CurrencyCodes.LocalCurrencyCode;

        private readonly IExchangeRateRepository _repository;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly ExchangeRateOptions _options;
        private readonly ILogger<ExchangeRateService> _logger;

        public ExchangeRateService(
            IExchangeRateRepository repository,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            IOptions<ExchangeRateOptions> options,
            ILogger<ExchangeRateService> logger)
        {
            _repository = repository;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _options = options.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<ExchangeRateResponse?> GetLatestAsync(string currencyCode, CancellationToken cancellationToken = default)
        {
            var code = NormalizeCode(currencyCode);
            if (_cache.TryGetValue(LatestCacheKey(code), out ExchangeRateResponse? cached))
                return cached;

            var entity = await TcmbRates()
                .Where(x => x.CurrencyCode == code)
                .OrderByDescending(x => x.RateDate)
                .FirstOrDefaultAsync(cancellationToken);

            var response = entity is null ? null : MapToResponse(entity);
            // Kur henüz yoksa kısa süre boş sonuç önbelleklenir; her AI logunda sorgu atılmaz
            _cache.Set(LatestCacheKey(code), response, response is null ? TimeSpan.FromMinutes(1) : LatestCacheDuration);
            return response;
        }

        /// <inheritdoc />
        public async Task<int> FetchLatestAsync(string? currencies = null, CancellationToken cancellationToken = default)
        {
            var codes = ConfiguredCurrencies(currencies);
            var bulletin = await TryFetchBulletinAsync(_options.TodayUrl, codes, cancellationToken)
                ?? throw new InvalidOperationException("Güncel kur bülteni alınamadı.");

            var saved = await SaveBulletinAsync(bulletin, cancellationToken);
            foreach (var code in codes)
                _cache.Remove(LatestCacheKey(code));

            return saved;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<DateOnly, decimal>> GetSellingRatesForDatesAsync(
            string currencyCode,
            IReadOnlyCollection<DateOnly> dates,
            bool fetchMissing,
            int maxFetches,
            CancellationToken cancellationToken = default)
        {
            var result = new Dictionary<DateOnly, decimal>();
            if (dates.Count == 0)
                return result;

            var code = NormalizeCode(currencyCode);
            var from = dates.Min().AddDays(-MaxDaysBack).ToDateTime(TimeOnly.MinValue);
            var to = dates.Max().ToDateTime(TimeOnly.MinValue);

            var known = (await TcmbRates()
                    .Where(x => x.CurrencyCode == code && x.RateDate >= from && x.RateDate <= to)
                    .Select(x => new { x.RateDate, x.ForexSelling })
                    .ToListAsync(cancellationToken))
                .ToDictionary(x => DateOnly.FromDateTime(x.RateDate), x => x.ForexSelling);

            // Geçmiş bültenden appsettings'teki dövizler ve istenen döviz yazılır
            var codes = new HashSet<string>(ConfiguredCurrencies(null), StringComparer.Ordinal) { code };

            var fetchesLeft = Math.Max(0, maxFetches);
            foreach (var date in dates.Distinct().OrderBy(d => d))
            {
                for (var back = 0; back <= MaxDaysBack; back++)
                {
                    var day = date.AddDays(-back);
                    if (known.TryGetValue(day, out var rate))
                    {
                        result[date] = rate;
                        break;
                    }

                    // Tabloda o günün bülteni yok: kaynaktan istenir; yoksa (tatil) bir önceki güne bakılır
                    if (!fetchMissing || fetchesLeft == 0)
                        continue;

                    fetchesLeft--;
                    var url = string.Format(CultureInfo.InvariantCulture, _options.HistoryUrlFormat, day.ToDateTime(TimeOnly.MinValue));
                    var bulletin = await TryFetchBulletinAsync(url, codes, cancellationToken);
                    if (bulletin is null)
                        continue;

                    await SaveBulletinAsync(bulletin, cancellationToken);
                    var fetched = bulletin.Rates.FirstOrDefault(r => r.CurrencyCode == code);
                    if (fetched is not null)
                        known[bulletin.RateDate] = fetched.ForexSelling;

                    if (known.TryGetValue(day, out rate))
                    {
                        result[date] = rate;
                        break;
                    }
                }
            }

            return result;
        }

        /// <inheritdoc />
        public async Task<List<ExchangeRateResponse>> GetListAsync(ExchangeRateListRequest request, CancellationToken cancellationToken = default)
        {
            var end = request.EndDate ?? DateOnly.FromDateTime(DateTime.Now);
            var start = request.StartDate ?? end.AddDays(-(ExchangeRateListRequest.DefaultDays - 1));
            if (start > end)
                throw AppErrors.ExchangeRateInvalidDateRange;
            if (end.DayNumber - start.DayNumber + 1 > ExchangeRateListRequest.MaxDays)
                throw AppErrors.ExchangeRateDateRangeTooLong(ExchangeRateListRequest.MaxDays);

            var from = start.ToDateTime(TimeOnly.MinValue);
            var to = end.ToDateTime(TimeOnly.MinValue);
            var query = TcmbRates().Where(x => x.RateDate >= from && x.RateDate <= to);

            if (!string.IsNullOrWhiteSpace(request.CurrencyCode))
            {
                var code = NormalizeCode(request.CurrencyCode);
                query = query.Where(x => x.CurrencyCode == code);
            }

            var entities = await query
                .OrderByDescending(x => x.RateDate)
                .ThenBy(x => x.CurrencyCode)
                .ToListAsync(cancellationToken);

            return entities.Select(MapToResponse).ToList();
        }

        /// <inheritdoc />
        public Task<List<string>> GetCurrenciesAsync(CancellationToken cancellationToken = default) =>
            TcmbRates()
                .Select(x => x.CurrencyCode)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

        /// <summary>TCMB kaynaklı, yerel para karşılığı kurlar.</summary>
        private IQueryable<ExchangeRate> TcmbRates() =>
            _repository.GetWhere(x => x.Source == ExchangeRateSources.Tcmb && x.LocalCurrencyCode == LocalCurrency, tracking: false);

        // ══════════════════════════════════════════════════════════════════════════════
        // KAYNAK (TCMB XML)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Bülteni indirip okur; bülten yoksa (404: tatil, hafta sonu, henüz yayımlanmamış) null.</summary>
        private async Task<ParsedBulletin?> TryFetchBulletinAsync(string url, IReadOnlySet<string> currencies, CancellationToken cancellationToken)
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 120));

            using var response = await client.GetAsync(url, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            var xml = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseBulletin(xml, currencies);
        }

        /// <summary>
        /// &lt;Tarih_Date Tarih="11.12.2026" Bulten_No="2026/234"&gt; altındaki &lt;Currency CurrencyCode="USD"&gt;
        /// kayıtlarını okur. Değerler Unit'e bölünür (ör. JPY 100 birim üzerinden yayımlanır).
        /// </summary>
        private static ParsedBulletin ParseBulletin(string xml, IReadOnlySet<string> currencies)
        {
            var root = XDocument.Parse(xml).Root ?? throw new FormatException("Kur bülteni boş.");
            var rateDate = DateOnly.ParseExact(
                (string?)root.Attribute("Tarih") ?? throw new FormatException("Kur bülteninde tarih yok."),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture);

            var rates = new List<ParsedRate>();
            foreach (var currency in root.Elements("Currency"))
            {
                var code = NormalizeCode((string?)currency.Attribute("CurrencyCode") ?? (string?)currency.Attribute("Kod") ?? string.Empty);
                if (!currencies.Contains(code))
                    continue;

                var unit = ParseDecimal(currency.Element("Unit")?.Value) is { } u && u > 0 ? u : 1m;
                var forexBuying = ParseDecimal(currency.Element("ForexBuying")?.Value);
                var forexSelling = ParseDecimal(currency.Element("ForexSelling")?.Value);
                if (forexBuying is null || forexSelling is null)
                    continue;

                rates.Add(new ParsedRate(
                    code,
                    forexBuying.Value / unit,
                    forexSelling.Value / unit,
                    ParseDecimal(currency.Element("BanknoteBuying")?.Value) / unit,
                    ParseDecimal(currency.Element("BanknoteSelling")?.Value) / unit));
            }

            return new ParsedBulletin(rateDate, (string?)root.Attribute("Bulten_No"), rates);
        }

        private async Task<int> SaveBulletinAsync(ParsedBulletin bulletin, CancellationToken cancellationToken)
        {
            if (bulletin.Rates.Count == 0)
                return 0;

            var rateDate = bulletin.RateDate.ToDateTime(TimeOnly.MinValue);
            var codes = bulletin.Rates.Select(r => r.CurrencyCode).ToList();
            var existing = await _repository
                .GetWhere(x => x.Source == ExchangeRateSources.Tcmb
                    && x.LocalCurrencyCode == LocalCurrency
                    && x.RateDate == rateDate
                    && codes.Contains(x.CurrencyCode))
                .ToListAsync(cancellationToken);

            var now = DateTime.Now;
            foreach (var rate in bulletin.Rates)
            {
                var entity = existing.FirstOrDefault(x => x.CurrencyCode == rate.CurrencyCode);
                if (entity is null)
                {
                    entity = new ExchangeRate
                    {
                        Id = Guid.NewGuid(),
                        Source = ExchangeRateSources.Tcmb,
                        CurrencyCode = rate.CurrencyCode,
                        LocalCurrencyCode = LocalCurrency,
                        RateDate = rateDate,
                        CreatedDate = now
                    };
                    await _repository.AddAsync(entity);
                }

                entity.BulletinNo = bulletin.BulletinNo;
                entity.ForexBuying = rate.ForexBuying;
                entity.ForexSelling = rate.ForexSelling;
                entity.BanknoteBuying = rate.BanknoteBuying;
                entity.BanknoteSelling = rate.BanknoteSelling;
                entity.LastFetchedDate = now;
                entity.UpdatedDate = now;
            }

            await _repository.SaveChangesAsync();
            _logger.LogInformation("Kur bülteni yazıldı. Tarih={RateDate} Bülten={BulletinNo} Adet={Count}",
                bulletin.RateDate, bulletin.BulletinNo, bulletin.Rates.Count);
            return bulletin.Rates.Count;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Virgüllü döviz listesi (boşsa appsettings); üç harfli olmayan kod atlanır, USD her zaman eklenir.</summary>
        private IReadOnlySet<string> ConfiguredCurrencies(string? currencies)
        {
            var source = string.IsNullOrWhiteSpace(currencies) ? _options.Currencies : currencies;
            var codes = (source ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(NormalizeCode)
                .Where(c => c.Length == 3 && c != LocalCurrency)
                .ToHashSet(StringComparer.Ordinal);

            // AI maliyetinin yerel para karşılığı için USD her zaman çekilir
            codes.Add(CurrencyCodes.Usd);
            return codes;
        }

        private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

        private static string LatestCacheKey(string code) => $"exchange-rate:latest:{LocalCurrency}:{code}";

        private static decimal? ParseDecimal(string? value) =>
            decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var result) ? result : null;

        private static ExchangeRateResponse MapToResponse(ExchangeRate entity) =>
            new(
                entity.Id,
                entity.Source,
                entity.CurrencyCode,
                entity.LocalCurrencyCode,
                DateOnly.FromDateTime(entity.RateDate),
                entity.BulletinNo,
                entity.ForexBuying,
                entity.ForexSelling,
                entity.BanknoteBuying,
                entity.BanknoteSelling,
                entity.LastFetchedDate);

        private sealed record ParsedRate(string CurrencyCode, decimal ForexBuying, decimal ForexSelling, decimal? BanknoteBuying, decimal? BanknoteSelling);

        private sealed record ParsedBulletin(DateOnly RateDate, string? BulletinNo, IReadOnlyList<ParsedRate> Rates);
    }
}
