using System;
using System.Globalization;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// Mağazanın ilk ürün aktarımında (bütün katalog) kalınan yer; WmsSyncStates.SyncCursor'da
    /// <c>catalog|{tarih}|{sayfa}|{okunan}</c> biçiminde durur.
    /// </summary>
    /// <param name="Until">Aktarımın başladığı an (UTC): kataloğun bu ana kadarki hâli okunur, sonrası değişen ürün taramasınındır.</param>
    /// <param name="Page">Okunacak sayfa.</param>
    /// <param name="ProcessedCount">Şimdiye kadar okunan ürün.</param>
    public sealed record WmsItemCatalogCursor(DateTime Until, int Page, int ProcessedCount)
    {
        private const string Prefix = "catalog";

        public static WmsItemCatalogCursor? Parse(string? value)
        {
            var parts = value?.Split('|');
            return parts is [Prefix, var until, var page, var processed]
                   && DateTime.TryParse(until, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var untilDate)
                   && int.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out var pageNumber)
                   && int.TryParse(processed, NumberStyles.None, CultureInfo.InvariantCulture, out var processedCount)
                ? new WmsItemCatalogCursor(untilDate, Math.Max(1, pageNumber), processedCount)
                : null;
        }

        public override string ToString()
            => string.Create(CultureInfo.InvariantCulture, $"{Prefix}|{Until:O}|{Page}|{ProcessedCount}");
    }
}
