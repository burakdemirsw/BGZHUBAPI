using System;

namespace Wms.Persistance.Concretes.Services
{
    /// <summary>
    /// Türkiye saati. WMS'in kayıt tarihleri (CreatedDate, MovementDate) UTC'dir; belge ve işlem tarihi (Nebim'deki gibi
    /// DocumentDate / OperationDate) deponun gününe, Türkiye saatine göre yazılır.
    /// </summary>
    internal static class WmsTime
    {
        private static readonly TimeZoneInfo Turkey = ResolveTurkey();

        public static DateTime UtcToTurkey(DateTime utc)
            => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkey);

        /// <summary>Türkiye saatindeki anın UTC karşılığı (gün süzgecini UTC kayıt tarihlerine çevirmek için).</summary>
        public static DateTime TurkeyToUtc(DateTime turkey)
            => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkey, DateTimeKind.Unspecified), Turkey);

        private static TimeZoneInfo ResolveTurkey()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
            }
            catch (TimeZoneNotFoundException)
            {
                // ICU'suz Windows'ta IANA kimliği bulunamazsa Windows kimliği kullanılır.
                return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
            }
        }
    }
}
