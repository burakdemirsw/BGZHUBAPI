#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.OrderTracking.Providers
{
    /// <summary>
    /// Ticimax'ta değişim: seçenekler siparişteki ürün kartının varyasyonlarıdır; değişim siparişi eski siparişin üyesine,
    /// adreslerine ve satır fiyatlarına göre açılır.
    /// </summary>
    public sealed class TicimaxOrderExchangeProvider : IOrderExchangeProvider
    {
        /// <summary>
        /// Siparişin Ticimax'teki kaynağı. E-Ticaret SMS ve siparişi Ticimax'ten alan sistemler BGZHUB'ın siparişlerini bu adla
        /// tanır (bkz. Storefront TicimaxStorefrontOrderGateway).
        /// </summary>
        private const string OrderSource = "BGZHUB";

        /// <summary>
        /// Ödeme tipi 1 (Havale). Ürünün bedeli ilk siparişte ödendiği için onaylı yazılır; kapıda ödeme yazılsaydı kargo
        /// müşteriden yeniden para isterdi.
        /// </summary>
        private const int BankTransferPaymentType = 1;

        private const string CurrencyCode = "TRY";
        private const string DefaultCountry = "Türkiye";
        private const double PriceTolerance = 0.01;

        /// <summary>Aynı talebin siparişi üyenin son siparişlerinde aranır.</summary>
        private const int RecentOrderCount = 50;

        private readonly ITicimaxService _ticimaxService;

        public TicimaxOrderExchangeProvider(ITicimaxService ticimaxService)
        {
            _ticimaxService = ticimaxService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        public bool CanCreateOrder => true;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderExchangeLineOptions>> GetOptionsAsync(
            Guid companyId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default)
        {
            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            var lines = FindLines(order, lineIds);
            var cards = await GetProductCardsAsync(companyId, lines, cancellationToken);

            return lines
                .Select(line => new OrderExchangeLineOptions(
                    LineIdOf(line),
                    GetExchangeableVariants(line, cards.GetValueOrDefault(line.UrunKartiID))
                        .Select(variant => new OrderExchangeVariant(
                            variant.Id.ToString(CultureInfo.InvariantCulture),
                            DescribeVariant(variant) ?? line.UrunAdi?.Trim() ?? "Aynı ürün",
                            (int)Math.Floor(variant.StockQuantity),
                            variant.Id == line.UrunID,
                            variant.ImageUrl))
                        .ToList()))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<OrderExchangeOrderResult> CreateOrderAsync(
            Guid companyId,
            OrderExchangeOrderRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var order = await FindOrderAsync(companyId, request.OrderNumber, cancellationToken);
            // Üye olmadan aynı talebin siparişi aranamaz; ikinci sipariş açılabilirdi.
            if (order.UyeID <= 0)
                throw AppErrors.TicimaxOrderMemberMissing;

            var marker = BuildReferenceMarker(request.Reference);
            if (await FindExchangeOrderAsync(companyId, order.UyeID, marker, cancellationToken) is { } existing)
                return new OrderExchangeOrderResult(existing, IsExisting: true);

            var lines = FindLines(order, request.Lines.Select(line => line.LineId).ToList())
                .ToDictionary(LineIdOf, StringComparer.Ordinal);
            var cards = await GetProductCardsAsync(companyId, [.. lines.Values], cancellationToken);
            var items = BuildItems(request.Lines, lines, cards);

            var total = items.Sum(item => item.Tutar * item.Adet);
            var vatTotal = items.Sum(item => item.KdvTutari * item.Adet);
            var now = DateTime.Now;
            var saved = await _ticimaxService.CreateExchangeOrderAsync(companyId, new WebSiparisSaveRequest
            {
                UyeId = order.UyeID,
                UyeAdi = $"{order.UyeAdi} {order.UyeSoyadi}".Trim(),
                UyeMail = order.Mail ?? string.Empty,
                UyeCep = order.TeslimatAdresi?.AliciTelefon ?? string.Empty,
                KargoAdresId = order.KargoAdresID,
                FaturaAdresId = order.FaturaAdresID,
                TeslimatAdres = MapDeliveryAddress(order.TeslimatAdresi),
                FaturaAdres = MapInvoiceAddress(order.FaturaAdresi),
                KargoFirmaId = order.KargoFirmaID,
                KargoTutari = 0,
                IndirimTutari = 0,
                // Kayıt ISO kodu ister; sipariş listesi TL döner.
                ParaBirimi = CurrencyCode,
                SiparisKaynagi = OrderSource,
                SiparisNotu = $"DEĞİŞİM SİPARİŞİ. {marker} Eski sipariş: {order.SiparisNo}. Müşteriden ödeme alınmaz.",
                SmsGonder = false,
                TeslimatTarihi = now,
                Urunler = items,
                UrunTutari = Round(total),
                UrunTutariKdv = Round(vatTotal),
                Odeme = new WebSiparisSaveOdeme
                {
                    OdemeTipi = BankTransferPaymentType,
                    OdemeDurumu = (int)WebOdemeDurumlari.Onaylandi,
                    Tutar = Round(total + vatTotal),
                    OdemeNotu = $"Bedeli {order.SiparisNo} numaralı siparişte ödendi.",
                    Tarih = now
                }
            }, cancellationToken);

            return new OrderExchangeOrderResult(saved.OrderNumber, IsExisting: false);
        }

        /// <summary>
        /// Satırlar eski siparişteki birim fiyatla yazılır; seçenek hâlâ satışta ve stokta olmalıdır. Ticimax KDV'yi satır
        /// tutarının üstüne ekler: <c>Tutar</c> KDV hariçtir ve <c>KdvTutari</c> ile toplamı KDV dahil fiyatı verir.
        /// </summary>
        private static List<WebSiparisSaveUrun> BuildItems(
            IReadOnlyList<OrderExchangeOrderLine> requestedLines,
            Dictionary<string, WebSiparisUrun> orderLines,
            Dictionary<int, TicimaxProductResponse> cards)
        {
            var items = new List<WebSiparisSaveUrun>(requestedLines.Count);
            foreach (var requested in requestedLines)
            {
                if (!orderLines.TryGetValue(requested.LineId, out var line))
                    throw AppErrors.TicimaxExchangeVariantUnavailable(null);

                // Aynı seçenek birden çok satırda istenmiş olabilir; stok toplam adede yetmelidir.
                var variant = GetExchangeableVariants(line, cards.GetValueOrDefault(line.UrunKartiID))
                    .FirstOrDefault(v => v.Id.ToString(CultureInfo.InvariantCulture) == requested.VariantId);
                var requestedQuantity = requestedLines.Where(l => l.VariantId == requested.VariantId).Sum(l => l.Quantity);
                if (variant is null || variant.StockQuantity < requestedQuantity)
                    throw AppErrors.TicimaxExchangeVariantUnavailable(variant is null ? line.UrunAdi : DescribeVariant(variant) ?? line.UrunAdi);

                var unitVat = line.KdvOrani > 0 ? line.Tutar * line.KdvOrani / 100d : line.KdvTutari;
                var roundedVat = Round(unitVat);
                items.Add(new WebSiparisSaveUrun
                {
                    UrunID = variant.Id,
                    Adet = requested.Quantity,
                    Tutar = Round(Round(line.Tutar + unitVat) - roundedVat),
                    KdvOrani = line.KdvOrani,
                    KdvTutari = roundedVat
                });
            }

            return items;
        }

        /// <summary>
        /// Satışta, stokta ve fiyatı siparişteki seçeneğin bugünkü fiyatıyla aynı olan seçenekler. Siparişteki seçenek
        /// üründen kaldırılmışsa fiyat karşılaştırılamaz, hepsi sunulur.
        /// </summary>
        private static IEnumerable<TicimaxVariantResponse> GetExchangeableVariants(WebSiparisUrun line, TicimaxProductResponse? card)
        {
            if (card is not { IsActive: true })
                return [];

            var ordered = card.Variants.FirstOrDefault(variant => variant.Id == line.UrunID);
            return card.Variants.Where(variant =>
                variant is { IsActive: true, StockQuantity: >= 1 }
                && (ordered is null || Math.Abs(PriceOf(variant) - PriceOf(ordered)) < PriceTolerance));
        }

        private static double PriceOf(TicimaxVariantResponse variant) =>
            variant.DiscountedPrice > 0 ? variant.DiscountedPrice : variant.SalePrice;

        private static string? DescribeVariant(TicimaxVariantResponse variant)
        {
            var values = variant.Attributes
                .Select(attribute => attribute.Value?.Trim())
                .Where(value => !string.IsNullOrEmpty(value))
                .ToList();
            return values.Count == 0 ? null : string.Join(" / ", values);
        }

        private async Task<Dictionary<int, TicimaxProductResponse>> GetProductCardsAsync(
            Guid companyId,
            IReadOnlyCollection<WebSiparisUrun> lines,
            CancellationToken cancellationToken)
        {
            var cards = new Dictionary<int, TicimaxProductResponse>();
            foreach (var cardId in lines.Select(line => line.UrunKartiID).Where(id => id > 0).Distinct())
            {
                var products = await _ticimaxService.GetProductsAsync(
                    companyId, new TicimaxProductQuery(ProductCardId: cardId, PageSize: 1), cancellationToken);
                if (products.FirstOrDefault(product => product.Id == cardId) is { } card)
                    cards[cardId] = card;
            }

            return cards;
        }

        private async Task<string?> FindExchangeOrderAsync(
            Guid companyId,
            int memberId,
            string marker,
            CancellationToken cancellationToken)
        {
            var orders = await _ticimaxService.SearchOrdersAsync(
                companyId, new TicimaxOrderSearchQuery(CustomerId: memberId, PageSize: RecentOrderCount), cancellationToken);

            return orders.FirstOrDefault(order =>
                order.UyeID == memberId
                && order.SiparisNotu?.Contains(marker, StringComparison.OrdinalIgnoreCase) == true
                && (WebSiparisDurumlari)order.Durum is not (WebSiparisDurumlari.Iptal or WebSiparisDurumlari.Silinmis))?.SiparisNo;
        }

        /// <summary>Sondaki nokta 1-RC-1'in 1-RC-12 ile karışmasını önler.</summary>
        private static string BuildReferenceMarker(string reference) => $"İade talebi: {reference}.";

        private async Task<WebSiparis> FindOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken) =>
            await _ticimaxService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken)
            ?? throw AppErrors.TicimaxOrderNotFoundInApi;

        private static List<WebSiparisUrun> FindLines(WebSiparis order, IReadOnlyCollection<string> lineIds) =>
            (order.Urunler ?? []).Where(line => lineIds.Contains(LineIdOf(line))).ToList();

        private static string LineIdOf(WebSiparisUrun line) => line.ID.ToString(CultureInfo.InvariantCulture);

        private static WebTeslimatAdres? MapDeliveryAddress(TeslimatAdres? address) =>
            address is null
                ? null
                : new WebTeslimatAdres
                {
                    AliciAdi = address.AliciAdi,
                    AliciTelefon = address.AliciTelefon,
                    Adres = address.Adres,
                    AdresTarifi = address.AdresTarifi,
                    Il = address.Il,
                    Ilce = address.Ilce,
                    Mahalle = address.Mahalle,
                    Semt = address.Semt,
                    PostaKodu = address.PostaKodu,
                    Ulke = CountryOf(address.Ulke)
                };

        private static WebFaturaAdres? MapInvoiceAddress(FaturaAdres? address) =>
            address is null
                ? null
                : new WebFaturaAdres
                {
                    AliciTelefon = address.AliciTelefon,
                    Adres = address.Adres,
                    Il = address.Il,
                    Ilce = address.Ilce,
                    Mahalle = address.Mahalle,
                    Semt = address.Semt,
                    Ulke = CountryOf(address.Ulke),
                    FirmaAdi = address.FirmaAdi,
                    VergiDairesi = address.VergiDairesi,
                    VergiNo = address.VergiNo,
                    isKurumsal = address.isKurumsal
                };

        private static string CountryOf(WebUlke? country) =>
            string.IsNullOrWhiteSpace(country?.Tanim) ? DefaultCountry : country.Tanim;

        private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
