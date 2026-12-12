using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ExchangeRate;

namespace Application.Services
{
    /// <summary>
    /// Döviz kurları (dbo.ExchangeRates, kaynak TCMB). Kurlar yerel para (<see cref="CurrencyCodes.LocalCurrencyCode"/>,
    /// "TRY") karşılığıdır; çevirmede döviz satış kuru kullanılır.
    /// </summary>
    public interface IExchangeRateService
    {
        /// <summary>
        /// Para biriminin en son bülteni (kısa süre önbelleklenir); hiç kur yoksa null. AI logu yazılırken çağrılır,
        /// bu yüzden kaynağa gitmez.
        /// </summary>
        Task<ExchangeRateResponse?> GetLatestAsync(string currencyCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Güncel bülteni kaynaktan çekip yazar (aynı bülten güncellenir); yazılan kur sayısını döner. currencies
        /// virgüllü döviz listesidir (EXCHANGE_RATE_SYNC işinin parametresi); boşsa appsettings değeri. USD her zaman
        /// çekilir.
        /// </summary>
        Task<int> FetchLatestAsync(string? currencies = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Her gün için o güne kadar yayımlanmış son bültenin döviz satış kurunu döner. fetchMissing ise tabloda
        /// karşılığı olmayan günlerin bülteni kaynaktan çekilir (en fazla maxFetches istek); bulunamayan gün sonuçta yoktur.
        /// </summary>
        Task<IReadOnlyDictionary<DateOnly, decimal>> GetSellingRatesForDatesAsync(
            string currencyCode,
            IReadOnlyCollection<DateOnly> dates,
            bool fetchMissing,
            int maxFetches,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Kaydedilmiş kurlar, yeni bülten başta (Döviz Kurları ekranı). Tarih aralığı boşsa son 30 gün; başlangıç
        /// bitişten sonraysa ya da aralık 366 günü aşarsa hata.
        /// </summary>
        Task<List<ExchangeRateResponse>> GetListAsync(ExchangeRateListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Tabloda kuru bulunan dövizler (ekrandaki döviz seçimi).</summary>
        Task<List<string>> GetCurrenciesAsync(CancellationToken cancellationToken = default);
    }
}
