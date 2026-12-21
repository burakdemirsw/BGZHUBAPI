using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Müşteriye açık sipariş takip ekranının veri kaynağı: sipariş numarasıyla siparişin
    /// durumunu ve kargo bilgisini sağlayıcıdan okur. Şu an yalnızca Ticimax desteklenir.
    /// </summary>
    public interface IOrderTrackingService
    {
        /// <summary>
        /// Sipariş sorgulama: siparişin özetini (durum, kargo firması, takip numarası) döner.
        /// Sağlayıcı desteklenmiyorsa veya sipariş yoksa <c>AppErrors.OrderTracking*</c> fırlatılır.
        /// </summary>
        Task<OrderTrackingSummaryResponse> GetOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sipariş numarası için doğrulama kodu üretir (sipariş sağlayıcıda yoksa kod üretilmez).
        /// Kod müşteriye SMS ile gider; yanıtta kodun kendisi dönmez.
        /// </summary>
        /// <param name="smsProviderCode">
        /// Doğrulama SMS'ini gönderecek sağlayıcı kodu (WmsOrderTrackingSettings'ten gelir).
        /// Boşsa şirketin aktif SMS extension'ı kullanılır.
        /// </param>
        Task<OrderTrackingVerificationResponse> SendVerificationCodeAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişin teslimat telefonuna serbest metin SMS gönderir (iade onay/ret bilgilendirmesi gibi).
        /// Telefon yoksa <c>AppErrors.OrderTrackingPhoneNotFound</c>, gönderim başarısızsa
        /// <c>AppErrors.OrderTrackingSmsFailed</c> fırlatılır; yanıt maskeli telefondur.
        /// </summary>
        Task<string> SendOrderSmsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string message,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sipariş detayı: siparişin tüm bilgilerini (tutarlar, adres, ürün satırları) döner.
        /// </summary>
        Task<OrderTrackingDetailResponse> GetOrderDetailAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişteki müşterinin **maskelenmemiş** adı. Müşteriye dönen yanıtlarda ad her zaman maskelidir
        /// (<c>B***k</c>); bu metot yalnızca belgeye (iade talebi gibi) yazmak için kullanılır, uçlardan
        /// doğrudan döndürülmez. Sipariş bulunamazsa sipariş okuma hataları fırlatılır.
        /// </summary>
        Task<string?> GetOrderCustomerNameAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişteki müşterinin **maskelenmemiş** adı, teslimat adresi, telefonu ve e-postası.
        /// İade gönderisinde paketi verecek taraf (shipper) kargo firmasına bu bilgiyle bildirilir;
        /// uçlardan doğrudan döndürülmez. Sipariş bulunamazsa sipariş okuma hataları fırlatılır.
        /// </summary>
        Task<OrderTrackingCustomerContactResponse> GetOrderCustomerContactAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebine açılmış kargo gönderisinin hareketleri; gönderi firmaya giden referans numarasıyla
        /// sorgulanır (referans ve firma WMS'teki gönderi kaydından gelir). Firmanın hareket sorgusu yoksa
        /// <c>IsTrackingSupported</c> false döner; sorgu hata verirse istisna fırlatılmaz, <c>IsQueryFailed</c> true olur.
        /// Teslim alan kişinin adı maskelidir.
        /// </summary>
        Task<OrderTrackingCargoTrackResponse> GetReturnCargoTrackingAsync(
            Guid companyId,
            string claimNumber,
            string? cargoProviderCode,
            string? cargoCompanyName,
            string referenceNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Müşterinin girdiği kodu doğrular ve doğruysa siparişin tüm bilgilerini döner.
        /// Kod yanlış veya süresi dolmuşsa <c>AppErrors.VerificationCode*</c> fırlatılır.
        /// </summary>
        Task<OrderTrackingDetailResponse> VerifyAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string key,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// SMS kodu yerine telefonla doğrulama: müşterinin yazdığı numara siparişin teslimat telefonuyla (son 10 hane)
        /// uyuşursa siparişin tüm bilgilerini döner. Numara uyuşmazsa <c>AppErrors.OrderTrackingPhoneMismatch</c>; aynı
        /// siparişe kısa sürede çok yanlış numara girilince <c>AppErrors.OrderTrackingPhoneAttemptsExceeded</c> fırlatılır.
        /// </summary>
        Task<OrderTrackingDetailResponse> VerifyByPhoneAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string phone,
            CancellationToken cancellationToken = default);
    }
}
