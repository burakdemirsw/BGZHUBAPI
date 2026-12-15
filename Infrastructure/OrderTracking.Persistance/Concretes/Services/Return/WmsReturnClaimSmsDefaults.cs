namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>Ayar tanımında da varsayılan yoksa kullanılan iade talebi SMS metinleri.</summary>
    internal static class WmsReturnClaimSmsDefaults
    {
        /// <summary>Talep oluşturulunca.</summary>
        public const string Created =
            "{brandName} - {orderNumber} numarali siparisiniz icin {claimNumber} numarali iade talebiniz alindi.";

        /// <summary>Talep onaylanınca.</summary>
        public const string Approved =
            "{brandName} - {claimNumber} numarali iade talebiniz onaylandi. Siparis: {orderNumber}";

        /// <summary>Talep reddedilince.</summary>
        public const string Rejected =
            "{brandName} - {claimNumber} numarali iade talebiniz reddedildi. Siparis: {orderNumber}";

        /// <summary>İade karşılığı hediye çeki açılınca; ayar ekranından değiştirilmez.</summary>
        public const string GiftVoucher =
            "{brandName} - {claimNumber} numarali iadeniz icin {amount} TL hediye ceki tanimlandi. Kod: {code}";

        /// <summary>Son kullanma günü biliniyorsa <see cref="GiftVoucher"/> metninin sonuna eklenir.</summary>
        public const string GiftVoucherValidUntil = " Son kullanim: {date}";
    }
}
