using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using TicimaxOrderService;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Enums;

namespace Wms.Persistance.Concretes.Services.OrderImport.Adapters
{
    /// <summary>
    /// Ticimax SOAP siparişlerini (WebSiparis) WMS aktarım modeline çevirir. Sayfa boyutu en fazla 100'dür;
    /// ürün ve ödeme detayları SelectSiparis yanıtında hazır gelir.
    /// </summary>
    public sealed class TicimaxOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 100;
        private readonly ITicimaxService _ticimaxService;

        public TicimaxOrderSourceAdapter(ITicimaxService ticimaxService)
        {
            _ticimaxService = ticimaxService;
        }

        public string ProviderCode => "ticimax";

        public TimeSpan MaxWindow => TimeSpan.FromDays(30);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var page = Math.Max(1, cursor.Page);
            // Ticimax tarihleri Türkiye saatiyle tutar; UTC sorulursa son üç saatin siparişi gelmez.
            var query = new TicimaxOrderQuery(StartDate: WmsTime.UtcToTurkey(windowStart), EndDate: WmsTime.UtcToTurkey(windowEnd), Page: page, PageSize: PageSize);
            var orders = await _ticimaxService.GetOrdersOrThrowAsync(companyId, query, cancellationToken);

            return new WmsOrderSourcePage(orders.Select(Map).ToList(), orders.Count >= PageSize, new WmsOrderSourceCursor(page + 1));
        }

        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var order = int.TryParse(orderNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0
                ? await _ticimaxService.GetOrderByOrderIdAsync(companyId, id, cancellationToken) ?? await _ticimaxService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken)
                : await _ticimaxService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);

            return order is null ? [] : [Map(order)];
        }

        internal static WmsOrderImportRequest Map(WebSiparis order)
        {
            var key = order.ID.ToString(CultureInfo.InvariantCulture);
            var shipment = order.TeslimatAdresi;
            var invoice = order.FaturaAdresi;
            var isCorporate = invoice?.isKurumsal == true || !string.IsNullOrWhiteSpace(invoice?.VergiNo);
            var firstPayment = order.Odemeler?.FirstOrDefault();

            var customer = new WmsImportCustomer(
                ExternalCustomerId: order.UyeID > 0 ? order.UyeID.ToString(CultureInfo.InvariantCulture) : null,
                FirstName: order.UyeAdi,
                LastName: order.UyeSoyadi,
                FullName: order.AdiSoyadi,
                Email: order.Mail,
                Phone: shipment?.AliciTelefon ?? invoice?.AliciTelefon)
            {
                TaxNumber = invoice?.VergiNo,
                TaxOffice = invoice?.VergiDairesi,
                CompanyName = isCorporate ? invoice?.FirmaAdi : null,
                IsCorporate = isCorporate,
                LanguageCode = order.SiparisDili
            };

            var lines = (order.Urunler ?? []).Select(item =>
            {
                var quantity = Math.Max(1, (int)Math.Round(item.Adet));
                var unitGross = (decimal)(item.SatisAniSatisFiyatKdv > 0 ? item.SatisAniSatisFiyatKdv : item.SatisAniSatisFiyat);
                var unitNet = (decimal)(item.SatisAniIndirimliFiyatKdv > 0 ? item.SatisAniIndirimliFiyatKdv : item.SatisAniIndirimliFiyat);

                return new WmsImportLine(
                    ExternalLineId: item.ID.ToString(CultureInfo.InvariantCulture),
                    Barcode: item.Barkod,
                    StockCode: item.StokKodu,
                    ProductName: item.UrunAdi,
                    Quantity: quantity,
                    UnitPriceGross: unitGross,
                    VatRate: (decimal)item.KdvOrani)
                {
                    ExternalProductId = item.UrunKartiID > 0 ? item.UrunKartiID.ToString(CultureInfo.InvariantCulture) : null,
                    ImageUrl = item.ResimYolu,
                    Description = item.EkSecenekList is { Count: > 0 } ? string.Join(", ", item.EkSecenekList.Select(o => o.Tanim).Where(t => !string.IsNullOrWhiteSpace(t))) : null,
                    UnitDiscount = unitNet > 0 ? Math.Max(0m, unitGross - unitNet) : 0m,
                    SourceStatus = item.DurumAd,
                    CancelReason = item.IadeNeden,
                    CurrencyCode = NormalizeCurrency(order.ParaBirimi)
                };
            }).ToList();

            return new WmsOrderImportRequest(
                SourceProvider: "ticimax",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: WmsImportText.FirstNonEmpty(order.SiparisNo, order.SiparisKodu, key) ?? key,
                OrderDate: order.SiparisTarihi == DateTime.MinValue ? DateTime.UtcNow : order.SiparisTarihi,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = key,
                SourceStatus = WmsImportText.FirstNonEmpty(order.SiparisDurumu, order.Durum.ToString(CultureInfo.InvariantCulture)),
                SourceLastModifiedDate = order.DurumGuncellemeTarihi ?? (order.DuzenlemeTarihi == DateTime.MinValue ? null : order.DuzenlemeTarihi),
                SalesChannel = order.SiparisKaynagi,
                CurrencyCode = NormalizeCurrency(order.ParaBirimi),
                SourcePaymentMethod = firstPayment is null ? null : $"OdemeTipi:{firstPayment.OdemeTipi}",
                IsCashOnDelivery = order.Odemeler?.Any(o => o.KapidaOdemeTutari > 0) == true,
                IsCommercial = isCorporate,
                IsGiftBoxRequested = order.HediyePaketiVar,
                GiftMessage = order.HediyePaketiNotu,
                CustomerNote = order.SiparisNotu,
                ShippingAddress = MapAddress(shipment),
                BillingAddress = MapAddress(invoice, order.AdiSoyadi),
                ShippingFee = (decimal)order.KargoTutari,
                Cargo = new WmsImportCargo(order.KargoFirmaTanim, WmsImportText.FirstNonEmpty(order.KargoTakipNo, order.KargoEntegrasyonTakipNo), order.KargoTakipLink)
                {
                    DeliveredDate = order.MusteriKargoTeslimTarihi
                },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        private static WmsImportAddress? MapAddress(TeslimatAdres? address)
        {
            if (address is null)
                return null;

            return new WmsImportAddress(WmsImportText.Trim(address.Adres) ?? "-", null, null, address.AliciAdi, address.AliciTelefon)
            {
                ExternalAddressId = address.ID > 0 ? address.ID.ToString(CultureInfo.InvariantCulture) : null,
                CountryCode = address.Ulke?.Alpha2Code,
                CityName = address.Il,
                DistrictName = address.Ilce,
                QuarterName = WmsImportText.FirstNonEmpty(address.Mahalle, address.Semt),
                PostalCode = address.PostaKodu
            };
        }

        private static WmsImportAddress? MapAddress(FaturaAdres? address, string? fallbackName)
        {
            if (address is null)
                return null;

            return new WmsImportAddress(WmsImportText.Trim(address.Adres) ?? "-", null, null, WmsImportText.FirstNonEmpty(fallbackName, address.FirmaAdi), address.AliciTelefon)
            {
                ExternalAddressId = address.ID > 0 ? address.ID.ToString(CultureInfo.InvariantCulture) : null,
                CompanyName = address.isKurumsal ? address.FirmaAdi : null,
                CountryCode = address.Ulke?.Alpha2Code,
                CityName = address.Il,
                DistrictName = address.Ilce,
                QuarterName = WmsImportText.FirstNonEmpty(address.Mahalle, address.Semt),
                TaxOffice = address.VergiDairesi,
                TaxNumber = address.VergiNo
            };
        }

        /// <summary>Ticimax para birimini "TL" olarak da dönebilir; ISO koda çevrilir.</summary>
        private static string NormalizeCurrency(string? currency)
        {
            var trimmed = WmsImportText.Trim(currency)?.ToUpperInvariant();
            return trimmed is null or "TL" ? WmsDefaults.LocalCurrencyCode : trimmed;
        }
    }
}
