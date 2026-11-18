using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.DTOs.Verification;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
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
        private const string TicimaxCode = OrderTrackingProviderCodes.Ticimax;

        /// <summary>
        /// İade talebi açılamayan durumlar: sipariş henüz hazırlanmaya başlamadıysa iade edilecek bir şey yoktur.
        /// Yeni bir durum metni çıkarsa buraya eklenir.
        /// </summary>
        private static readonly string[] NotReturnableStatusNames = ["siparisalindi", "siparisalindi."];

        /// <summary>
        /// İptal edilmiş siparişe iade talebi açılamaz. Sağlayıcı iptali farklı metinlerle yazdığı için
        /// ("İptal", "İptal Edildi", "Kısmi İptal" ...) durum adında anahtar kelime aranır.
        /// </summary>
        private static readonly string[] CancelledStatusKeywords = ["iptal"];

        /// <summary>
        /// "Teslim Edildi" durum adının <see cref="Normalize"/> sonrası hali; durum kodu gelmediğinde
        /// kapıda ödeme kuralı teslimatı bununla anlar.
        /// </summary>
        private const string DeliveredStatusName = "teslimedildi";

        /// <summary>Şirket ayarı tanımlı değilse sipariş tarihinden itibaren iade talebi süresi (gün).</summary>
        private const int DefaultReturnClaimRequestDayLimit = 30;

        /// <summary>
        /// Ticimax ödeme satırının onay durumu (<c>WebSiparisOdeme.Onaylandi</c>): 1 "Onaylandı",
        /// 4 "İptal Edilmiş". Diğer değerler beklemede / hatalı ödemelerdir; tahsil edilmemiş
        /// ödeme müşteriye gösterilmez ve iade yöntemini belirlemez.
        /// </summary>
        private const int ApprovedPaymentStatus = 1;

        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly ITicimaxService _ticimaxService;
        private readonly IVerificationCodeService _verificationCodeService;
        private readonly ISmsSenderService _smsSenderService;
        private readonly ICompanySettingService _companySettingService;
        private readonly ICargoSenderService _cargoSenderService;
        private readonly IOrderReturnClaimQuantityService _returnClaimQuantityService;

        public OrderTrackingService(
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            ITicimaxService ticimaxService,
            IVerificationCodeService verificationCodeService,
            ISmsSenderService smsSenderService,
            ICompanySettingService companySettingService,
            ICargoSenderService cargoSenderService,
            IOrderReturnClaimQuantityService returnClaimQuantityService)
        {
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _ticimaxService = ticimaxService;
            _verificationCodeService = verificationCodeService;
            _smsSenderService = smsSenderService;
            _companySettingService = companySettingService;
            _cargoSenderService = cargoSenderService;
            _returnClaimQuantityService = returnClaimQuantityService;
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
            var returnEligibility = await ResolveReturnEligibilityAsync(
                companyId, extensionId, order, normalizedOrderNumber, cancellationToken);

            return MapToSummary(order, normalizedOrderNumber, returnEligibility);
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
            var returnEligibility = await ResolveReturnEligibilityAsync(
                companyId, extensionId, order, normalizedOrderNumber, cancellationToken);

            return MapToDetail(order, normalizedOrderNumber, returnEligibility);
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
        /// İade gönderisinde paketi veren taraf siparişin müşterisidir: ad teslimat adresindeki alıcı,
        /// yoksa üye adı; adres/il/ilçe/telefon teslimat adresinden, e-posta üyeden okunur. Maskeleme yok.
        /// </summary>
        public async Task<OrderTrackingCustomerContactResponse> GetOrderCustomerContactAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var (order, _) = await GetProviderOrderAsync(companyId, extensionId, orderNumber, cancellationToken);
            var address = order.TeslimatAdresi;

            return new OrderTrackingCustomerContactResponse(
                Trim(address?.AliciAdi) ?? Trim(order.UyeAdi),
                JoinAddress(address),
                Trim(address?.Mahalle) ?? Trim(address?.Semt),
                Trim(address?.Il),
                Trim(address?.Ilce),
                Trim(address?.PostaKodu),
                Trim(address?.AliciTelefon),
                Trim(order.Mail));
        }

        /// <summary>
        /// Kargo firmasına giden açık adres: mahalle/semt + adres + adres tarifi tek metinde; il/ilçe
        /// ayrı alanlarda gittiği için tekrar edilmez.
        /// </summary>
        private static string? JoinAddress(TeslimatAdres? address)
        {
            if (address is null)
                return null;

            var parts = new[] { Trim(address.Mahalle) ?? Trim(address.Semt), Trim(address.Adres), Trim(address.AdresTarifi) }
                .Where(p => p is not null);

            var joined = string.Join(" ", parts);
            return joined.Length == 0 ? null : joined;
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

            var returnEligibility = await ResolveReturnEligibilityAsync(
                companyId, extensionId, order, normalizedOrderNumber, cancellationToken);

            return MapToDetail(order, normalizedOrderNumber, returnEligibility);
        }

        /// <summary>
        /// İade gönderisinin hareketleri: gönderi firmaya giden referans numarasıyla sorgulanır; müşteriye
        /// gösterilen numara da paketi şubeye teslim ederken kullandığı bu referanstır. Firmanın hareket
        /// sorgusu yoksa (ya da referans boşsa) boş liste döner; sorgu hata verirse (hata kargo servisinde
        /// loglanır) ekran bozulmasın diye istisna yutulur. Ekran müşteriye açık olduğu için teslim alan
        /// kişinin adı maskelenir.
        /// </summary>
        public async Task<OrderTrackingCargoTrackResponse> GetReturnCargoTrackingAsync(
            Guid companyId,
            string claimNumber,
            string? cargoProviderCode,
            string? cargoCompanyName,
            string referenceNumber,
            CancellationToken cancellationToken = default)
        {
            var normalizedClaimNumber = Trim(claimNumber);
            var companyName = Trim(cargoCompanyName);
            var reference = Trim(referenceNumber);

            if (reference is null || !_cargoSenderService.SupportsTracking(cargoProviderCode))
                return new(normalizedClaimNumber, companyName, reference, false, false, []);

            try
            {
                var movements = await _cargoSenderService.GetShipmentMovementsAsync(
                    companyId, cargoProviderCode!, reference, cancellationToken);

                return new(
                    normalizedClaimNumber,
                    companyName,
                    reference,
                    true,
                    false,
                    movements.Select(m => m with { DeliveredTo = MaskCustomerName(m.DeliveredTo) }).ToList());
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return new(normalizedClaimNumber, companyName, reference, true, true, []);
            }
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
        private static OrderTrackingSummaryResponse MapToSummary(
            WebSiparis order,
            string orderNumber,
            ReturnEligibility returnEligibility) =>
            new(
                ResolveOrderNumber(order, orderNumber),
                MaskCustomerName(order.UyeAdi),
                ToNullableDate(order.SiparisTarihi),
                Trim(order.SiparisDurumu),
                Trim(order.KargoFirmaTanim),
                Trim(order.KargoTakipNo),
                returnEligibility.CanRequestReturn,
                returnEligibility.BlockReasons);

        /// <summary>Detay: özet alanlar + durum kodu, takip bağlantısı, tutarlar, ödeme tipi, adres ve ürünler.</summary>
        private static OrderTrackingDetailResponse MapToDetail(
            WebSiparis order,
            string orderNumber,
            ReturnEligibility returnEligibility)
        {
            var payment = GetMainPayment(order);

            return new(
                ResolveOrderNumber(order, orderNumber),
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
                returnEligibility.CanRequestReturn,
                returnEligibility.BlockReasons,
                GetGrandTotal(order),
                order.ToplamTutar,
                order.ToplamKdv,
                order.KargoTutari,
                TicimaxPaymentTypeMap.ResolveCode(payment?.OdemeTipi),
                payment?.OdemeTipi,
                GetPaymentTypeName(payment),
                Trim(order.SiparisNotu),
                MapAddress(order.TeslimatAdresi),
                MapItems(order, returnEligibility.ClaimedQuantities));
        }

        /// <summary>
        /// Sağlayıcının döndüğü sipariş numarası, boşsa istekteki numara. İade belgeleri bu numarayla
        /// yazıldığı için talep edilmiş adet de bununla okunur.
        /// </summary>
        private static string ResolveOrderNumber(WebSiparis order, string requestedOrderNumber) =>
            string.IsNullOrWhiteSpace(order.SiparisNo) ? requestedOrderNumber : order.SiparisNo;

        /// <summary>
        /// Siparişin ödenecek genel toplamı: Ticimax'ın kendi genel toplamı (<c>SiparisToplamTutari</c>)
        /// okunur, çünkü KDV ve kargo yanında kapıda ödeme hizmet bedeli / hediye çeki gibi kalemleri de
        /// içerir; <c>ToplamTutar</c> yalnızca KDV hariç ürün toplamıdır. Sağlayıcı genel toplamı
        /// yazmamışsa bilinen kalemlerden (ürün + KDV + kargo) hesaplanır.
        /// </summary>
        private static double GetGrandTotal(WebSiparis order) =>
            order.SiparisToplamTutari > 0
                ? order.SiparisToplamTutari
                : Math.Round(order.ToplamTutar + order.ToplamKdv + order.KargoTutari, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Faturanın görüntüleme adresi: Ticimax e-arşiv/e-fatura adresini iki alandan birinde döner.
        /// </summary>
        private static string? GetInvoiceUrl(WebSiparis order) =>
            Trim(order.FaturaUrl) ?? Trim(order.EFaturaUrl);

        /// <summary>
        /// Siparişin esas ödemesi: Ticimax aynı siparişte birden çok ödeme satırı tutar ve bunların
        /// bir kısmı iptal/hatalı olabilir (ör. iptal edilmiş kapıda ödeme + onaylanmış sanal pos).
        /// Müşteriye gösterilen ve iade yöntemini belirleyen ödeme tahsil edilendir; bu yüzden önce
        /// onaylanmış satırlar aranır, birden fazlaysa tutarı en büyük olanı alınır. Onaylanmış satır
        /// yoksa (ödeme henüz beklemede) tutarı en büyük satır esas alınır.
        /// </summary>
        private static WebSiparisOdeme? GetMainPayment(WebSiparis order)
        {
            var payments = order.Odemeler;
            if (payments is null || payments.Count == 0)
                return null;

            return payments
                       .Where(payment => payment.Onaylandi == ApprovedPaymentStatus)
                       .OrderByDescending(payment => payment.Tutar)
                       .FirstOrDefault()
                   ?? payments
                       .OrderByDescending(payment => payment.Tutar)
                       .FirstOrDefault();
        }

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
        /// Sipariş ürünleri; iade talebi ekranı iade edilecek satırları ve kalan adedi buradan seçtirir.
        /// </summary>
        private static List<OrderTrackingItemResponse> MapItems(
            WebSiparis order,
            IReadOnlyDictionary<int, int> claimedQuantities)
        {
            if (order.Urunler is null)
                return [];

            return order.Urunler
                .Select(item => MapItem(item, claimedQuantities.GetValueOrDefault(item.ID)))
                .ToList();
        }

        /// <summary>
        /// İade edilebilir adet hesabının girdisi: satır kimliği, barkod ve satın alınan adet.
        /// </summary>
        private static List<OrderReturnLineReference> GetReturnLineReferences(WebSiparis order) =>
            order.Urunler is null
                ? []
                : order.Urunler
                    .Select(item => new OrderReturnLineReference(item.ID, Trim(item.Barkod), GetPurchasedQuantity(item)))
                    .ToList();

        /// <summary>
        /// İade adedi tam sayıdır; sağlayıcı adedi ondalıklı tutabildiği için tam kısmı iade edilebilir.
        /// </summary>
        private static int GetPurchasedQuantity(WebSiparisUrun item) =>
            Math.Max(0, (int)Math.Floor(item.Adet));

        /// <summary>
        /// Satırın müşteriye gösterilen tutarları KDV dahildir. Ticimax satırdaki fiyatları <b>birim</b> bazında
        /// ve KDV hariç döner (<c>Tutar</c>: 2 adetlik 3.400 TL'lik satırda 1.545,45); satır toplamı adetle
        /// çarpılarak bulunur. KDV satırın oranıyla (<c>KdvOrani</c>) eklenir; oran gelmezse sağlayıcının birim
        /// KDV tutarı (<c>KdvTutari</c>) kullanılır. Yuvarlama en sonda yapılır: yuvarlanmış birim fiyatı adetle
        /// çarpmak satır toplamını kuruş kaydırır. Kalan iade adedi satın alınan adetten talep edilen adet
        /// düşülerek bulunur.
        /// </summary>
        private static OrderTrackingItemResponse MapItem(WebSiparisUrun item, int claimedQuantity)
        {
            var vatRate = item.KdvOrani;
            var quantity = item.Adet;
            var unitPriceExcludingVat = item.Tutar;

            var unitVat = vatRate > 0
                ? unitPriceExcludingVat * vatRate / 100d
                : item.KdvTutari;

            var unitPrice = unitPriceExcludingVat + unitVat;

            return new OrderTrackingItemResponse(
                item.ID,
                Trim(item.UrunAdi),
                Trim(item.StokKodu),
                Trim(item.Barkod),
                quantity,
                RoundAmount(unitPrice),
                RoundAmount(unitPrice * quantity),
                vatRate,
                RoundAmount(unitVat * quantity),
                RoundAmount(unitPriceExcludingVat),
                RoundAmount(unitPriceExcludingVat * quantity),
                Trim(item.ResimYolu),
                item.Durum,
                Trim(item.DurumAd),
                MapItemOptions(item),
                claimedQuantity,
                Math.Max(0, GetPurchasedQuantity(item) - claimedQuantity));
        }

        private static double RoundAmount(double value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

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
        /// İade talebi açılabilirliği: sipariş durumu "Sipariş Alındı" ya da iptal olmamalı (sipariş henüz
        /// hazırlanmaya başlamamışsa veya iptal edilmişse iade edilecek bir şey yoktur), kapıda ödemeli
        /// siparişte durum "Teslim Edildi" olmalı (tahsilat teslimatta yapıldığı için teslimattan önce
        /// iade edilecek bir ödeme yoktur) ve sipariş tarihinden bu yana şirket ayarındaki gün sayısı
        /// (<c>return_claim_request_day_limit</c>, varsayılan 30; 0 = sınırsız) geçmemiş olmalıdır.
        ///
        /// İade ürün satırı ve adet bazındadır: bir siparişe birden çok talep açılabilir, ancak bir adet
        /// yalnızca bir kez iade edilir (iptal edilmemiş her talep adedi tüketir). Satırların tamamı talep
        /// edilmişse sipariş de iadeye kapanır. Engel varsa müşteriye gösterilecek gerekçeler de döner.
        /// </summary>
        private async Task<ReturnEligibility> ResolveReturnEligibilityAsync(
            Guid companyId,
            Guid extensionId,
            WebSiparis order,
            string orderNumber,
            CancellationToken cancellationToken)
        {
            var settings = await _companySettingService.GetValuesAsync(companyId);
            var dayLimit = ResolveReturnClaimRequestDayLimit(settings);

            var lines = GetReturnLineReferences(order);
            var claimedQuantities = await _returnClaimQuantityService.GetClaimedQuantitiesAsync(
                companyId, extensionId, ResolveOrderNumber(order, orderNumber), lines, cancellationToken);

            var reasons = EvaluateReturnEligibility(
                order.SiparisDurumu,
                order.Durum,
                IsCashOnDelivery(order),
                ToNullableDate(order.SiparisTarihi),
                dayLimit);

            if (IsFullyClaimed(lines, claimedQuantities))
                reasons.Add("Siparişteki tüm ürünler için iade talebi oluşturulmuş.");

            return new ReturnEligibility(reasons.Count == 0, reasons, claimedQuantities);
        }

        /// <summary>
        /// İade edilebilir adedi olan her satır talep edilmiş mi? Adedi olmayan satır (ör. 1'den küçük
        /// ondalık adet) hesaba katılmaz; hiç satır yoksa sipariş talep edilmiş sayılmaz.
        /// </summary>
        private static bool IsFullyClaimed(
            List<OrderReturnLineReference> lines,
            IReadOnlyDictionary<int, int> claimedQuantities)
        {
            var returnableLines = lines.Where(line => line.Quantity > 0).ToList();

            return returnableLines.Count > 0
                && returnableLines.All(line => claimedQuantities.GetValueOrDefault(line.LineId) >= line.Quantity);
        }

        /// <summary>
        /// Sipariş kapıda ödemeli mi: yalnızca başarılı (<c>Onaylandi</c> = 1) ödeme satırlarının ödeme tipine
        /// (<c>OdemeTipi</c> 2 nakit / 3 kredi kartı) bakılır. İptal edilmiş ya da beklemede kalmış bir kapıda
        /// ödeme satırı siparişi kapıda ödemeli yapmaz. Onaylı satırlardan herhangi biri kapıda ödemeyse
        /// (ör. hediye çeki + kapıda ödeme) sipariş kapıda ödemeli sayılır.
        /// </summary>
        private static bool IsCashOnDelivery(WebSiparis order) =>
            order.Odemeler is not null
            && order.Odemeler.Any(payment =>
                payment.Onaylandi == ApprovedPaymentStatus
                && TicimaxPaymentTypeMap.IsCashOnDelivery(payment.OdemeTipi));

        /// <summary>
        /// Sipariş teslim edildi mi: Ticimax durum kodu (<see cref="WebSiparisDurumlari.TeslimEdildi"/>),
        /// kod gelmezse durum adı okunur.
        /// </summary>
        private static bool IsDelivered(int statusCode, string normalizedStatus) =>
            statusCode == (int)WebSiparisDurumlari.TeslimEdildi || normalizedStatus == DeliveredStatusName;

        /// <summary>Talep süresi şirket ayarından okunur; tanım yoksa veya geçersizse 30 gün, 0 = sınırsız.</summary>
        private static int ResolveReturnClaimRequestDayLimit(CompanySettingValues settings)
        {
            var dayLimit = settings.GetInt(
                CompanySettingKeys.ReturnClaimRequestDayLimit,
                DefaultReturnClaimRequestDayLimit);

            return dayLimit < 0 ? DefaultReturnClaimRequestDayLimit : dayLimit;
        }

        /// <summary>
        /// Sipariş düzeyindeki kural: durum, ödeme tipi ve sipariş tarihi kontrolü. Saf fonksiyondur,
        /// engel gerekçelerini döner (boşsa engel yok). Durum gerekçeleri tek seferde yazılır: hazırlanan
        /// ya da iptal edilen siparişe ayrıca kapıda ödeme gerekçesi eklenmez.
        /// </summary>
        private static List<string> EvaluateReturnEligibility(
            string? statusName,
            int statusCode,
            bool isCashOnDelivery,
            DateTime? orderDate,
            int dayLimit)
        {
            var reasons = new List<string>();

            var normalizedStatus = Normalize(statusName);
            if (normalizedStatus.Length == 0 || NotReturnableStatusNames.Contains(normalizedStatus))
                reasons.Add("Siparişiniz henüz hazırlanma aşamasında olduğu için iade talebi oluşturulamaz.");
            else if (CancelledStatusKeywords.Any(keyword => normalizedStatus.Contains(keyword, StringComparison.Ordinal)))
                reasons.Add("Siparişiniz iptal edildiği için iade talebi oluşturulamaz.");
            else if (isCashOnDelivery && !IsDelivered(statusCode, normalizedStatus))
                reasons.Add("Kapıda ödemeli siparişlerde iade talebi, sipariş teslim edildikten sonra oluşturulabilir.");

            if (orderDate is null)
                reasons.Add("Sipariş tarihi okunamadığı için iade talebi oluşturulamaz.");
            else if (dayLimit > 0 && (DateTime.UtcNow.Date - orderDate.Value.Date).TotalDays > dayLimit)
                reasons.Add($"İade talebi süresi dolmuş: talep, sipariş tarihinden itibaren {dayLimit} gün içinde oluşturulabilir.");

            return reasons;
        }

        /// <summary>
        /// İade talebinin açılabilirliği, açılamıyorsa müşteriye gösterilecek gerekçeler ve satır kimliğine
        /// göre iptal edilmemiş taleplere girmiş adet.
        /// </summary>
        private sealed record ReturnEligibility(
            bool CanRequestReturn,
            List<string> BlockReasons,
            IReadOnlyDictionary<int, int> ClaimedQuantities);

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
