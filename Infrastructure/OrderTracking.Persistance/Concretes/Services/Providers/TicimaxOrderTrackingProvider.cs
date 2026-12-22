#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using TicimaxOrderService;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// Ticimax siparişini (<see cref="WebSiparis"/>) sipariş takip modeline çevirir. Ticimax'a özgü kurallar
    /// (durum adları, ödeme satırı onayı, KDV hariç birim fiyat) burada kalır.
    /// </summary>
    public sealed class TicimaxOrderTrackingProvider : IOrderTrackingOrderProvider
    {
        /// <summary>
        /// İade talebi açılamayan durumlar: sipariş henüz hazırlanmaya başlamadıysa iade edilecek bir şey yoktur.
        /// Yeni bir durum metni çıkarsa buraya eklenir.
        /// </summary>
        private static readonly string[] NotReturnableStatusNames = ["siparisalindi", "siparisalindi."];

        /// <summary>
        /// İptal edilmiş siparişe iade talebi açılamaz. Ticimax iptali farklı metinlerle yazdığı için
        /// ("İptal", "İptal Edildi", "Kısmi İptal" ...) durum adında anahtar kelime aranır.
        /// </summary>
        private static readonly string[] CancelledStatusKeywords = ["iptal"];

        /// <summary>
        /// "Teslim Edildi" durum adının <see cref="Normalize"/> sonrası hali; durum kodu gelmediğinde
        /// teslimat bununla anlaşılır.
        /// </summary>
        private const string DeliveredStatusName = "teslimedildi";

        /// <summary>
        /// Ticimax ödeme satırının onay durumu (<c>WebSiparisOdeme.Onaylandi</c>): 1 "Onaylandı",
        /// 4 "İptal Edilmiş". Diğer değerler beklemede / hatalı ödemelerdir; tahsil edilmemiş
        /// ödeme müşteriye gösterilmez ve iade yöntemini belirlemez.
        /// </summary>
        private const int ApprovedPaymentStatus = 1;

        /// <summary>POS hata dönüşü: "kod - mesaj" (ör. "6 - Müşteri ödeme yapmaktan vazgeçti...").</summary>
        private static readonly Regex PosErrorPattern = new(@"^\s*\d+\s*-\s*\D", RegexOptions.Compiled);

        /// <summary>Ticimax ödeme tipi: 2 Kapıda Ödeme (Nakit), 3 Kapıda Ödeme (Kredi Kartı).</summary>
        private const int CashOnDeliveryCashType = 2;
        private const int CashOnDeliveryCardType = 3;

        /// <summary>Sayılabilecek en çok sipariş: daha fazlasında sayım siteyi uzun süre meşgul ederdi.</summary>
        private const int MaxCountedOrders = 10_000;

        private const string TurkeyTimeZoneId = "Europe/Istanbul";

        private readonly ITicimaxService _ticimaxService;

        public TicimaxOrderTrackingProvider(ITicimaxService ticimaxService)
        {
            _ticimaxService = ticimaxService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        /// <remarks>
        /// Ticimax'ın servis hatası yutulmaz: hata "sipariş bulunamadı" sayılırsa müşteri var olan siparişini sorgulayamaz,
        /// iade açamaz ve hatanın izi kalmaz.
        /// </remarks>
        public async Task<OrderTrackingProviderOrder?> GetOrderAsync(
            Guid companyId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var order = await _ticimaxService.GetOrderByOrderNumberOrThrowAsync(companyId, orderNumber, cancellationToken);
            return order is null ? null : Map(order, orderNumber);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderTrackingProviderOrder>?> GetOrdersByCustomerAsync(
            Guid companyId,
            string externalCustomerId,
            int limit,
            CancellationToken cancellationToken = default)
        {
            // Üye numarası okunamazsa süzgeçsiz arama yapılmaz: bütün müşterilerin siparişleri dönerdi.
            if (!int.TryParse(externalCustomerId, NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) || memberId <= 0)
                return [];

            var orders = await _ticimaxService.SearchOrdersAsync(
                companyId, new TicimaxOrderSearchQuery(CustomerId: memberId, IncludeItems: true, PageSize: limit), cancellationToken);

            return orders
                .Where(order => order.UyeID == memberId && !string.IsNullOrWhiteSpace(order.SiparisNo))
                .Select(order => Map(order, order.SiparisNo))
                .ToList();
        }

        /// <inheritdoc />
        public Task<int?> CountOrdersAsync(
            Guid companyId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default)
        {
            // Ticimax sipariş tarihini Türkiye saatiyle tutar; bitiş anı aralığa girmez.
            var turkey = TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
            return _ticimaxService.CountOrdersAsync(
                companyId,
                TimeZoneInfo.ConvertTimeFromUtc(startUtc, turkey),
                TimeZoneInfo.ConvertTimeFromUtc(endUtc, turkey).AddSeconds(-1),
                MaxCountedOrders,
                cancellationToken);
        }

        private static OrderTrackingProviderOrder Map(WebSiparis order, string requestedOrderNumber)
        {
            var payment = GetMainPayment(order);
            var statusName = Trim(order.SiparisDurumu);

            return new OrderTrackingProviderOrder(
                string.IsNullOrWhiteSpace(order.SiparisNo) ? requestedOrderNumber : order.SiparisNo,
                Trim(order.UyeAdi),
                Trim(order.Mail),
                ToNullableDate(order.SiparisTarihi),
                ResolveState(order.Durum, order.SiparisDurumu),
                order.Durum,
                statusName,
                Trim(order.KargoFirmaTanim),
                Trim(order.KargoTakipNo),
                Trim(order.KargoTakipLink),
                Trim(order.FaturaNo),
                ToNullableDate(order.FaturaTarihi),
                // Ticimax e-arşiv / e-fatura adresini iki alandan birinde döner.
                Trim(order.FaturaUrl) ?? Trim(order.EFaturaUrl),
                GetGrandTotal(order),
                order.ToplamTutar,
                order.ToplamKdv,
                order.KargoTutari,
                payment is null
                    ? null
                    : new OrderTrackingProviderPayment(
                        TicimaxPaymentTypeMap.ResolveCode(payment.OdemeTipi),
                        payment.OdemeTipi,
                        GetPaymentTypeName(payment)),
                ResolveCashOnDelivery(order),
                Trim(order.SiparisNotu),
                MapAddress(order.TeslimatAdresi),
                MapItems(order),
                order.KargoFirmaID > 0 ? order.KargoFirmaID.ToString(CultureInfo.InvariantCulture) : null,
                IsMarketplace: order.IsMarketplace,
                IsPaymentApproved: order.Odemeler?.Any(odeme => odeme.Onaylandi == ApprovedPaymentStatus) == true);
        }

        /// <summary>
        /// Durum sınıfı: durum adı boş ya da "Sipariş Alındı" ise hazırlanmamış, adında "iptal" geçiyorsa iptal;
        /// durum kodu (<see cref="WebSiparisDurumlari.TeslimEdildi"/>) ya da adı teslimi gösteriyorsa teslim edildi;
        /// iade talebi, kısmi iade ve iadesi mağazaya ulaşmış kodlarında iade talebi alındı.
        /// </summary>
        private static OrderTrackingOrderState ResolveState(int statusCode, string? statusName)
        {
            var normalized = Normalize(statusName);

            if (normalized.Length == 0 || NotReturnableStatusNames.Contains(normalized))
                return OrderTrackingOrderState.Received;

            if (CancelledStatusKeywords.Any(keyword => normalized.Contains(keyword, StringComparison.Ordinal)))
                return OrderTrackingOrderState.Cancelled;

            if (statusCode == (int)WebSiparisDurumlari.TeslimEdildi || normalized == DeliveredStatusName)
                return OrderTrackingOrderState.Delivered;

            if (statusCode is (int)WebSiparisDurumlari.IadeTalepAlindi
                or (int)WebSiparisDurumlari.KismiIadeTalebi
                or (int)WebSiparisDurumlari.IadeUlastiOdemeYapilacak
                or (int)WebSiparisDurumlari.KismiIadeYapildi)
                return OrderTrackingOrderState.ReturnRequested;

            return OrderTrackingOrderState.InProgress;
        }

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
        /// Siparişin esas ödemesi: Ticimax aynı siparişte birden çok ödeme satırı tutar ve bunların
        /// bir kısmı iptal/hatalı olabilir (ör. iptal edilmiş kapıda ödeme + onaylanmış sanal pos);
        /// iade satırının tutarı eksidir. Müşteriye gösterilen ve iade yöntemini belirleyen ödeme
        /// tahsil edilendir: onaylanmış, tutarı artı satırlar aranır; aralarında ödeme sayfasının hata
        /// döndürdüğü deneme (<see cref="HasPosError"/>) varsa o elenir, çünkü müşteri kartta vazgeçip
        /// havaleyle ödeyince mağaza havaleyi onaylarken yarım kalan kart denemesi de onaylı
        /// görünebiliyor. Kalanlardan tutarı en büyük, eşitse en son yapılan alınır. Onaylanmış satır
        /// yoksa (ödeme henüz beklemede) tutarı en büyük satır esas alınır.
        /// </summary>
        private static WebSiparisOdeme? GetMainPayment(WebSiparis order)
        {
            var payments = order.Odemeler;
            if (payments is null || payments.Count == 0)
                return null;

            var approved = payments
                .Where(payment => payment.Onaylandi == ApprovedPaymentStatus && payment.Tutar > 0)
                .ToList();
            var collected = approved.Where(payment => !HasPosError(payment)).ToList();

            return PickLargestLatest(collected.Count > 0 ? collected : approved)
                   ?? PickLargestLatest(payments);
        }

        /// <summary>Tutarı en büyük ödeme satırı; tutar eşitse en son yapılan.</summary>
        private static WebSiparisOdeme? PickLargestLatest(IEnumerable<WebSiparisOdeme> payments) =>
            payments
                .OrderByDescending(payment => payment.Tutar)
                .ThenByDescending(payment => payment.Tarih)
                .ThenByDescending(payment => payment.ID)
                .FirstOrDefault();

        /// <summary>
        /// Ödeme sayfası hata döndürdü mü: Ticimax başarısız sanal pos denemesinde POS'un hata kodunu ve
        /// mesajını <c>PosReferansID</c>'ye yazar ("6 - Müşteri ödeme yapmaktan vazgeçti ve ödeme sayfasından
        /// ayrıldı."); başarılı ödemede alan boştur ya da yalnız referans numarasıdır.
        /// </summary>
        private static bool HasPosError(WebSiparisOdeme payment) =>
            !string.IsNullOrWhiteSpace(payment.PosReferansID) && PosErrorPattern.IsMatch(payment.PosReferansID);

        /// <summary>
        /// Ödeme tipinin müşteriye gösterilen adı: önce ödeme tipi kodunun karşılığı okunur,
        /// tanımsız kodda ödeme satırındaki alanlardan çıkarılır.
        /// </summary>
        private static string? GetPaymentTypeName(WebSiparisOdeme payment)
        {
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

        /// <summary>
        /// Kapıda ödeme: yalnızca onaylı (<c>Onaylandi</c> = 1) ödeme satırlarının tipine bakılır; iptal edilmiş ya da
        /// beklemede kalmış bir kapıda ödeme satırı siparişi kapıda ödemeli yapmaz. Onaylı satırlardan biri kapıda
        /// ödemeyse (ör. hediye çeki + kapıda ödeme) sipariş kapıda ödemelidir. Tahsil edilecek tutar kapıda ödeme
        /// satırlarının tutarıdır (karma ödemede yalnızca kapıda ödenecek kısım); gelmezse siparişin genel toplamı.
        /// </summary>
        private static OrderTrackingCashOnDelivery? ResolveCashOnDelivery(WebSiparis order)
        {
            var codPayments = (order.Odemeler ?? [])
                .Where(payment => payment.Onaylandi == ApprovedPaymentStatus
                               && TicimaxPaymentTypeMap.IsCashOnDelivery(payment.OdemeTipi))
                .ToList();

            if (codPayments.Count == 0)
                return null;

            var amount = codPayments.Sum(payment => payment.Tutar);
            if (amount <= 0)
                amount = order.SiparisToplamTutari;

            bool? isCash = codPayments.All(payment => payment.OdemeTipi == CashOnDeliveryCashType)
                ? true
                : codPayments.All(payment => payment.OdemeTipi == CashOnDeliveryCardType)
                    ? false
                    : null;

            return new OrderTrackingCashOnDelivery(
                isCash,
                Math.Round((decimal)amount, 2, MidpointRounding.AwayFromZero));
        }

        private static OrderTrackingProviderAddress? MapAddress(TeslimatAdres? address) =>
            address is null
                ? null
                : new OrderTrackingProviderAddress(
                    Trim(address.AliciAdi),
                    Trim(address.AliciTelefon),
                    Trim(address.Il),
                    Trim(address.Ilce),
                    Trim(address.Semt),
                    Trim(address.Mahalle) ?? Trim(address.Semt),
                    JoinAddress(address),
                    Trim(address.PostaKodu));

        /// <summary>
        /// Kargo firmasına giden açık adres: mahalle/semt + adres + adres tarifi tek metinde; il/ilçe
        /// ayrı alanlarda gittiği için tekrar edilmez.
        /// </summary>
        private static string? JoinAddress(TeslimatAdres address)
        {
            var parts = new[] { Trim(address.Mahalle) ?? Trim(address.Semt), Trim(address.Adres), Trim(address.AdresTarifi) }
                .Where(p => p is not null);

            var joined = string.Join(" ", parts);
            return joined.Length == 0 ? null : joined;
        }

        private static List<OrderTrackingProviderItem> MapItems(WebSiparis order) =>
            order.Urunler is null ? [] : order.Urunler.Select(MapItem).ToList();

        /// <summary>
        /// Ticimax satırdaki fiyatları <b>birim</b> bazında ve KDV hariç döner (<c>Tutar</c>: 2 adetlik 3.400 TL'lik
        /// satırda 1.545,45). KDV satırın oranıyla (<c>KdvOrani</c>) eklenir; oran gelmezse sağlayıcının birim KDV
        /// tutarı (<c>KdvTutari</c>) kullanılır. İade adedi tam sayıdır; Ticimax adedi ondalıklı tutabildiği için
        /// tam kısmı iade edilebilir.
        /// </summary>
        private static OrderTrackingProviderItem MapItem(WebSiparisUrun item)
        {
            var vatRate = item.KdvOrani;
            var unitPriceExcludingVat = item.Tutar;
            var unitVat = vatRate > 0
                ? unitPriceExcludingVat * vatRate / 100d
                : item.KdvTutari;

            return new OrderTrackingProviderItem(
                item.ID.ToString(CultureInfo.InvariantCulture),
                Trim(item.UrunAdi),
                Trim(item.StokKodu),
                Trim(item.Barkod),
                item.Adet,
                Math.Max(0, (int)Math.Floor(item.Adet)),
                unitPriceExcludingVat,
                unitVat,
                vatRate,
                Trim(item.ResimYolu),
                item.Durum,
                Trim(item.DurumAd),
                MapItemOptions(item),
                item.UrunKartiID > 0 ? item.UrunKartiID.ToString(CultureInfo.InvariantCulture) : null);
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

        /// <summary>Ticimax varsayılan (0001-01-01) tarihleri boş sayılır.</summary>
        private static DateTime? ToNullableDate(DateTime value) =>
            value <= DateTime.MinValue.AddYears(1) ? null : value;

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
