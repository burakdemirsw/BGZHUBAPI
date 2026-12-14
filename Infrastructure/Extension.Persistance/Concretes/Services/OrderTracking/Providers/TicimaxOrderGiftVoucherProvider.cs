#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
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
    /// <summary>Ticimax'ta iade tutarı kadar hediye çeki açar (SiparisServis.HediyeCekiOlustur).</summary>
    /// <remarks>
    /// <c>IndirimTipi</c> sayılarının hangisinin tutar, hangisinin yüzde olduğu Ticimax belgelerinde yazmaz. Yüzde olarak
    /// açılmış bir çek mağazaya zarar verir; bu yüzden çek açıldıktan sonra siteden geri okunur ve yalnız tutarı doğru
    /// görünen çekin kodu döner. İlk sayı yüzde çıkarsa diğeri denenir; yanlış açılan çek yalnız o üyeye ve tek
    /// kullanımlıktır, kodu müşteriye verilmez ve hata mesajında mağazaya silinmek üzere yazılır.
    /// </remarks>
    public sealed class TicimaxOrderGiftVoucherProvider : IOrderGiftVoucherProvider
    {
        private static readonly int[] DiscountTypes = [0, 1];

        /// <summary>Karıştırılabilen harf ve rakamlar (0 / O, 1 / I) kullanılmaz; kodu müşteri elle yazabilir.</summary>
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const string CodePrefix = "IADE";
        private const int CodeLength = 8;

        private const string TurkeyTimeZoneId = "Europe/Istanbul";
        private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

        private readonly ITicimaxService _ticimaxService;

        public TicimaxOrderGiftVoucherProvider(ITicimaxService ticimaxService)
        {
            _ticimaxService = ticimaxService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        public async Task<OrderGiftVoucherResult> CreateAsync(
            Guid companyId,
            OrderGiftVoucherRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var order = await _ticimaxService.FindOrderAsync(
                            companyId, new TicimaxOrderQuery(OrderNumber: request.OrderNumber), cancellationToken)
                        ?? throw AppErrors.TicimaxOrderNotFoundInApi;
            // Üyesiz açılan çeki kodu bilen herkes kullanabilirdi.
            if (order.UyeID <= 0)
                throw AppErrors.TicimaxOrderMemberMissing;

            var unverifiedCodes = new List<string>();
            foreach (var discountType in DiscountTypes)
            {
                var code = await _ticimaxService.CreateGiftVoucherAsync(
                    companyId, BuildRequest(order, request, discountType), cancellationToken);

                var voucher = await _ticimaxService.GetGiftVoucherAsync(companyId, code, cancellationToken);
                if (voucher is not null && IsAmount(voucher.DiscountValue, request.Amount))
                    return new OrderGiftVoucherResult(code, request.Amount);

                unverifiedCodes.Add(code);

                // Diğer sayı yalnız ilkinin yüzde olduğu anlaşılınca denenir; okunamayan çekin yanına ikincisi açılmaz.
                if (voucher?.DiscountValue?.Contains('%') != true)
                    break;
            }

            throw AppErrors.TicimaxGiftVoucherNotVerified(unverifiedCodes);
        }

        private static WebHediyeCekiOlusturRequest BuildRequest(WebSiparis order, OrderGiftVoucherRequest request, int discountType)
        {
            var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));

            return new WebHediyeCekiOlusturRequest
            {
                Kod = $"{CodePrefix}{RandomNumberGenerator.GetString(CodeAlphabet, CodeLength)}",
                UyeID = order.UyeID,
                UyeAdi = order.UyeAdi ?? string.Empty,
                IndirimTipi = discountType,
                IndirimDegeri = (double)request.Amount,
                KullanimSayisi = 1,
                UyeMaksimumKullanimSayisi = 1,
                MinimumUrunTutari = 0,
                // İade bedeli olduğu için indirimli üründe ve kampanyayla birlikte de geçer.
                IndirimliUrunleKullanilabilir = true,
                BaskaKampanyalarlaBilestirilebilir = true,
                BirlestirilebilirKampanyalar = [],
                KargoUcretsiz = false,
                TarihBaslagic = now.Date,
                TarihBitis = request.ValidUntil.Date.AddDays(1).AddSeconds(-1),
                WebAktif = true,
                MobilAktif = true,
                AndroidAktif = true,
                IOSAktif = true
            };
        }

        /// <summary>Sitenin metin olarak döndüğü indirim ("250", "250,00 TL") istenen tutar mı; yüzde ise değildir.</summary>
        internal static bool IsAmount(string? discountValue, decimal amount)
        {
            if (string.IsNullOrWhiteSpace(discountValue) || discountValue.Contains('%'))
                return false;

            var number = new string(discountValue.Where(c => char.IsDigit(c) || c is ',' or '.').ToArray());
            return new[] { TurkishCulture, CultureInfo.InvariantCulture }.Any(culture =>
                decimal.TryParse(number, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, culture, out var value)
                && Math.Abs(value - amount) < 0.01m);
        }
    }
}
