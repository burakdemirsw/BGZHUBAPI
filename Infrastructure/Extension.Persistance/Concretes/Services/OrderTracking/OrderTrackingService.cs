using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.DTOs.Verification;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// Sipariş takip ekranının veri kaynağı. Extension Id'sinden sağlayıcı çözülür ve siparişi
    /// o sağlayıcıdan okunur; şu an yalnızca Ticimax desteklenir.
    /// </summary>
    public class OrderTrackingService : IOrderTrackingService
    {
        private const string TicimaxCode = "ticimax";

        /// <summary>
        /// İade talebi açılamayan durumlar: sipariş henüz hazırlanmaya başlamadıysa iade edilecek bir şey yoktur.
        /// Yeni bir durum metni çıkarsa buraya eklenir.
        /// </summary>
        private static readonly string[] NotReturnableStatusNames = ["siparisalindi", "siparisalindi."];

        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly ITicimaxService _ticimaxService;
        private readonly IVerificationCodeService _verificationCodeService;
        private readonly ISmsSenderService _smsSenderService;

        public OrderTrackingService(
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            ITicimaxService ticimaxService,
            IVerificationCodeService verificationCodeService,
            ISmsSenderService smsSenderService)
        {
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _ticimaxService = ticimaxService;
            _verificationCodeService = verificationCodeService;
            _smsSenderService = smsSenderService;
        }

        /// <summary>
        /// Sipariş sorgulama: siparişin özetini döner (ürünler ve tutarlar detay ucundadır).
        /// </summary>
        public async Task<OrderTrackingSummaryResponse> GetOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var (order, normalizedOrderNumber) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);
            return MapToSummary(order, normalizedOrderNumber);
        }

        /// <summary>
        /// Sipariş detayı: siparişin tüm bilgilerini döner.
        /// </summary>
        public async Task<OrderTrackingDetailResponse> GetOrderDetailAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var (order, normalizedOrderNumber) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);
            return MapToDetail(order, normalizedOrderNumber);
        }

        /// <summary>
        /// Belgeye yazılacak müşteri adı: sağlayıcıdaki üye adı, yoksa teslimat adresindeki alıcı adı.
        /// Müşteriye dönen yanıtlardaki maskeleme burada uygulanmaz.
        /// </summary>
        public async Task<string?> GetOrderCustomerNameAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var (order, _) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);
            return Trim(order.UyeAdi) ?? Trim(order.TeslimatAdresi?.AliciAdi);
        }

        /// <summary>
        /// Sipariş numarası için doğrulama kodu üretir. Sipariş sağlayıcıda yoksa kod üretilmez,
        /// böylece geçersiz numaralarla kod üretilemez.
        /// </summary>
        public async Task<OrderTrackingVerificationResponse> SendVerificationCodeAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default)
        {
            var (order, normalizedOrderNumber) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);

            var phone = order.TeslimatAdresi?.AliciTelefon;
            if (string.IsNullOrWhiteSpace(phone))
                throw AppErrors.OrderTrackingPhoneNotFound;

            var code = await _verificationCodeService.CreateAsync(
                new CreateVerificationCodeRequest(companyId, extensionId, normalizedOrderNumber));

            var smsResult = await _smsSenderService.SendSmsAsync(companyId, phone, BuildSmsMessage(code.Key), smsProviderCode, cancellationToken);
            if (!smsResult.IsSuccess)
                throw AppErrors.OrderTrackingSmsFailed(smsResult.ErrorMessage);

            // Kod yalnızca müşteriye ulaştıktan sonra doğrulanabilir hale gelir.
            var activated = await _verificationCodeService.ActivateAsync(code.Id);

            return new OrderTrackingVerificationResponse(
                normalizedOrderNumber,
                MaskPhone(phone),
                activated.ExpireDate,
                activated.RemainingSeconds);
        }

        /// <summary>
        /// Siparişin teslimat telefonuna serbest metin SMS gönderir; doğrulama kodu akışıyla aynı
        /// telefon kaynağını ve sağlayıcı seçimini kullanır.
        /// </summary>
        public async Task<string> SendOrderSmsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string message,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default)
        {
            var (order, _) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);

            var phone = order.TeslimatAdresi?.AliciTelefon;
            if (string.IsNullOrWhiteSpace(phone))
                throw AppErrors.OrderTrackingPhoneNotFound;

            var smsResult = await _smsSenderService.SendSmsAsync(companyId, phone, message, smsProviderCode, cancellationToken);
            if (!smsResult.IsSuccess)
                throw AppErrors.OrderTrackingSmsFailed(smsResult.ErrorMessage);

            return MaskPhone(phone);
        }

        /// <summary>
        /// Müşterinin girdiği kodu doğrular; doğruysa siparişin takip bilgisini döner.
        /// </summary>
        public async Task<OrderTrackingDetailResponse> VerifyAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string key,
            CancellationToken cancellationToken = default)
        {
            var (order, normalizedOrderNumber) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);

            await _verificationCodeService.VerifyAsync(
                new VerifyVerificationCodeRequest(companyId, extensionId, normalizedOrderNumber, key));

            return MapToDetail(order, normalizedOrderNumber);
        }

        /// <summary>
        /// Extension'ı doğrular ve siparişi sağlayıcıdan okur; üç uç da aynı kontrollerden geçer.
        /// </summary>
        private async Task<(WebSiparis Order, string OrderNumber)> GetProviderOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken)
        {
            var normalizedOrderNumber = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedOrderNumber))
                throw AppErrors.OrderTrackingOrderNumberRequired;

            var extension = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == extensionId, tracking: false)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.OrderTrackingExtensionNotFound;

            var providerCode = extension.Code.Trim().ToLowerInvariant();
            if (providerCode != TicimaxCode)
                throw AppErrors.OrderTrackingProviderNotSupported(providerCode);

            var isEnabled = await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extensionId && x.IsEnabled, tracking: false)
                .AnyAsync(cancellationToken);

            if (!isEnabled)
                throw AppErrors.OrderTrackingExtensionNotEnabled(providerCode);

            var order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, normalizedOrderNumber, cancellationToken)
                ?? throw AppErrors.OrderTrackingOrderNotFound;

            return (order, normalizedOrderNumber);
        }

        /// <summary>Sorgulama satırı: ekrandaki tabloda görünen alanlar.</summary>
        private static OrderTrackingSummaryResponse MapToSummary(WebSiparis order, string orderNumber) =>
            new(
                string.IsNullOrWhiteSpace(order.SiparisNo) ? orderNumber : order.SiparisNo,
                MaskCustomerName(order.UyeAdi),
                ToNullableDate(order.SiparisTarihi),
                Trim(order.SiparisDurumu),
                Trim(order.KargoFirmaTanim),
                Trim(order.KargoTakipNo),
                CanRequestReturn(order.SiparisDurumu, order.KargoTakipNo));

        /// <summary>Detay: özet alanlar + durum kodu, takip bağlantısı, tutarlar, ödeme tipi, adres ve ürünler.</summary>
        private static OrderTrackingDetailResponse MapToDetail(WebSiparis order, string orderNumber)
        {
            var payment = GetMainPayment(order);

            return new(
                string.IsNullOrWhiteSpace(order.SiparisNo) ? orderNumber : order.SiparisNo,
                MaskCustomerName(order.UyeAdi),
                ToNullableDate(order.SiparisTarihi),
                order.Durum,
                Trim(order.SiparisDurumu),
                Trim(order.KargoFirmaTanim),
                Trim(order.KargoTakipNo),
                Trim(order.KargoTakipLink),
                Trim(order.FaturaNo),
                ToNullableDate(order.FaturaTarihi),
                GetInvoiceUrl(order),
                CanRequestReturn(order.SiparisDurumu, order.KargoTakipNo),
                order.ToplamTutar,
                order.ToplamKdv,
                order.KargoTutari,
                TicimaxPaymentTypeMap.ResolveCode(payment?.OdemeTipi),
                payment?.OdemeTipi,
                GetPaymentTypeName(payment),
                Trim(order.SiparisNotu),
                MapAddress(order.TeslimatAdresi),
                MapItems(order));
        }

        /// <summary>
        /// Faturanın görüntüleme adresi: Ticimax e-arşiv/e-fatura adresini iki alandan birinde döner.
        /// </summary>
        private static string? GetInvoiceUrl(WebSiparis order) =>
            Trim(order.FaturaUrl) ?? Trim(order.EFaturaUrl);

        /// <summary>
        /// Siparişin ödemesi: Ticimax birden çok ödeme satırı dönebildiği için tutarı en büyük olan
        /// satır esas ödeme sayılır (ör. hediye çeki + kredi kartı).
        /// </summary>
        private static WebSiparisOdeme? GetMainPayment(WebSiparis order) =>
            order.Odemeler?
                .OrderByDescending(payment => payment.Tutar)
                .FirstOrDefault();

        /// <summary>
        /// Ödeme tipinin müşteriye gösterilen adı: önce ödeme tipi kodunun karşılığı okunur,
        /// tanımsız kodda ödeme satırındaki alanlardan çıkarılır.
        /// </summary>
        private static string? GetPaymentTypeName(WebSiparisOdeme? payment)
        {
            if (payment is null)
                return null;

            var name = TicimaxPaymentTypeMap.ResolveName(payment.OdemeTipi);
            if (name is not null)
                return name;

            if (payment.KapidaOdemeTutari > 0)
                return "Kapıda Ödeme";

            if (payment.HavaleBankaID > 0 || payment.HavaleHesapID > 0)
                return "Havale/EFT";

            if (payment.KKOdemeBankaID > 0)
                return "Kredi Kartı";

            return null;
        }

        /// <summary>Teslimat adresi; açık adres metni taşınmaz, yalnızca il/ilçe/semt döner.</summary>
        private static OrderTrackingAddressResponse? MapAddress(TeslimatAdres? address) =>
            address is null
                ? null
                : new OrderTrackingAddressResponse(
                    MaskCustomerName(address.AliciAdi),
                    MaskPhone(address.AliciTelefon),
                    Trim(address.Il),
                    Trim(address.Ilce),
                    Trim(address.Semt));

        private static string BuildSmsMessage(string key) =>
            $"Siparis takip dogrulama kodunuz: {key}";

        /// <summary>
        /// Sipariş ürünleri; iade talebi ekranı iade edilecek satırları buradan seçtirir.
        /// </summary>
        private static List<OrderTrackingItemResponse> MapItems(WebSiparis order)
        {
            if (order.Urunler is null)
                return [];

            return order.Urunler
                .Select(item => new OrderTrackingItemResponse(
                    item.ID,
                    Trim(item.UrunAdi),
                    Trim(item.StokKodu),
                    Trim(item.Barkod),
                    item.Adet,
                    item.SatisAniIndirimliFiyatKdv,
                    item.Tutar,
                    Trim(item.ResimYolu),
                    item.Durum,
                    Trim(item.DurumAd),
                    MapItemOptions(item)))
                .ToList();
        }

        /// <summary>Varyasyon/ek seçenek metinleri (renk, beden ...).</summary>
        private static List<string> MapItemOptions(WebSiparisUrun item) =>
            item.EkSecenekList is null
                ? []
                : item.EkSecenekList
                    .Select(option => Trim(option.Tanim))
                    .Where(text => text is not null)
                    .Select(text => text!)
                    .ToList();

        /// <summary>
        /// İade talebi açılabilmesi için sipariş durumu "Sipariş Alındı" olmamalı ve kargo takip numarası
        /// düşmüş olmalıdır: takip numarası yoksa paket henüz yola çıkmamıştır, iade edilecek bir şey yoktur.
        /// </summary>
        private static bool CanRequestReturn(string? statusName, string? cargoTrackingNumber)
        {
            if (string.IsNullOrWhiteSpace(cargoTrackingNumber))
                return false;

            var normalized = Normalize(statusName);
            return normalized.Length > 0 && !NotReturnableStatusNames.Contains(normalized);
        }

        /// <summary>
        /// Türkçe karakterleri ve boşlukları atarak durum adını karşılaştırılabilir hale getirir.
        /// </summary>
        private static string Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var lowered = value.Trim().ToLowerInvariant()
                .Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g")
                .Replace("ü", "u").Replace("ö", "o").Replace("ç", "c");

            return new string(lowered.Where(c => !char.IsWhiteSpace(c)).ToArray());
        }

        /// <summary>
        /// Ekran müşteriye açık olduğu için ad soyad maskelenir: "Gökhan Öz" → "G****n Öz".
        /// </summary>
        private static string? MaskCustomerName(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                return null;

            var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var masked = parts.Select(MaskWord);

            return string.Join(' ', masked);
        }

        private static string MaskWord(string word) =>
            word.Length <= 2 ? word : $"{word[0]}{new string('*', word.Length - 2)}{word[^1]}";

        /// <summary>Ticimax varsayılan (0001-01-01) tarihleri boş sayılır.</summary>
        private static DateTime? ToNullableDate(DateTime value) =>
            value <= DateTime.MinValue.AddYears(1) ? null : value;

        /// <summary>
        /// Telefonun yalnızca son dört hanesi gösterilir: "5321234567" → "******4567".
        /// </summary>
        private static string? MaskPhone(string? phone)
        {
            var digits = new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.Length < 4)
                return null;

            return new string('*', digits.Length - 4) + digits[^4..];
        }

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
