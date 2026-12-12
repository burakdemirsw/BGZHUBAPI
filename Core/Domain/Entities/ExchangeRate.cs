#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bir para biriminin bir bültendeki yerel para (<see cref="LocalCurrencyCode"/>, "TRY") karşılığı
    /// (dbo.ExchangeRates). EXCHANGE_RATE_SYNC işi TCMB'den saatlik çeker; aynı bülten (kaynak + para birimi + yerel
    /// para + tarih) tek satırdır, tekrar çekilince güncellenir. Çevirmede döviz satış kuru (<see cref="ForexSelling"/>)
    /// kullanılır.
    /// </summary>
    public class ExchangeRate : BaseEntity
    {
        /// <summary>Kurun kaynağı (ExchangeRateSources, ör. "TCMB").</summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>ISO para birimi kodu (ör. "USD").</summary>
        public string CurrencyCode { get; set; } = string.Empty;

        /// <summary>Kurun karşılığı olan yerel para birimi ("TRY"; TCMB kurları TL karşılığıdır).</summary>
        public string LocalCurrencyCode { get; set; } = string.Empty;

        /// <summary>Bültenin tarihi (TCMB iş günlerinde ~15:30'da yayımlar; tatilde önceki bülten geçerlidir).</summary>
        public DateTime RateDate { get; set; }

        /// <summary>Kaynağın bülten numarası (ör. "2026/234").</summary>
        public string? BulletinNo { get; set; }

        public decimal ForexBuying { get; set; }
        public decimal ForexSelling { get; set; }
        public decimal? BanknoteBuying { get; set; }
        public decimal? BanknoteSelling { get; set; }

        /// <summary>Kurun kaynaktan en son okunduğu an.</summary>
        public DateTime LastFetchedDate { get; set; }
    }
}
