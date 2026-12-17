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
using Extension.Application.Services.Marketplace;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
/// <remarks>
/// <c>IndirimTipi</c> sayılarının (0 / 1) hangisinin tutar, hangisinin yüzde olduğu Ticimax belgelerinde yazmaz; 100 TL yerine %100
/// açılmış bir çek mağazaya zarar verir. Bu yüzden ilk çekten önce zararsız bir deneme çeki (değeri 1, yalnız o gün, en az 1.000.000 TL
/// alışverişe) açılıp siteden geri okunur ve sayıların anlamı öğrenilir; öğrenilen API açık kaldıkça hatırlanır. Asıl çek de açıldıktan
/// sonra geri okunur, indirimi istendiği gibi görünmeyenin kodu dönmez ve hata mesajında mağazaya silinmek üzere yazılır.
/// </remarks>
public sealed class TicimaxGiftVoucherIssuer(ITicimaxService ticimaxService) : ITicimaxGiftVoucherIssuer
{
    /// <summary>Karıştırılabilen harf ve rakamlar (0 / O, 1 / I) kullanılmaz; kodu müşteri elle yazabilir.</summary>
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 8;
    private const string ProbeCodePrefix = "DENEME";
    private const decimal ProbeMinimumAmount = 1_000_000m;
    private const string TurkeyTimeZoneId = "Europe/Istanbul";

    private static readonly TimeSpan ProbeRetryDelay = TimeSpan.FromHours(6);

    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Yüzde indirimin <c>IndirimTipi</c> sayısı (bütün Ticimax sitelerinde aynıdır); henüz öğrenilmediyse null.</summary>
    private static int? percentType;

    /// <summary>Sayıların anlamı öğrenilemediyse her çek isteğinde yeniden deneme çeki açılmasın diye beklenen an (UTC).</summary>
    private static DateTime nextProbeDate = DateTime.MinValue;

    /// <inheritdoc />
    public async Task<string> IssueAsync(Guid companyId, TicimaxGiftVoucherRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.MemberId <= 0)
            throw AppErrors.TicimaxOrderMemberMissing;

        var percent = percentType ??= await FindPercentTypeAsync(companyId, request, cancellationToken);
        var isPercent = request.Discount == TicimaxGiftVoucherDiscount.Percent;

        var (code, discountValue) = await CreateAsync(companyId, request, isPercent ? percent : 1 - percent, cancellationToken);
        return IsDiscount(discountValue, isPercent, request.Value)
            ? code
            : throw AppErrors.TicimaxGiftVoucherNotVerified([code]);
    }

    /// <summary>
    /// Deneme çekleriyle yüzde indirimin sayısını bulur: geri okunan indirimi "%" taşıyan sayı yüzdedir. Hiçbiri taşımıyorsa tutar ile
    /// yüzde ayırt edilemez, çek açılmaz.
    /// </summary>
    private async Task<int> FindPercentTypeAsync(Guid companyId, TicimaxGiftVoucherRequest request, CancellationToken cancellationToken)
    {
        if (DateTime.UtcNow < nextProbeDate)
            throw AppErrors.TicimaxGiftVoucherNotVerified([]);

        var probe = new TicimaxGiftVoucherRequest
        {
            MemberId = request.MemberId,
            MemberName = request.MemberName,
            CodePrefix = ProbeCodePrefix,
            Discount = request.Discount,
            Value = 1,
            MinimumAmount = ProbeMinimumAmount,
            ValidUntil = GetTurkeyNow(),
            IsCombinable = false,
        };

        var probeCodes = new List<string>();
        foreach (var discountType in new[] { 1, 0 })
        {
            var (code, discountValue) = await CreateAsync(companyId, probe, discountType, cancellationToken);
            if (discountValue?.Contains('%') == true)
                return discountType;
            probeCodes.Add(code);
        }

        nextProbeDate = DateTime.UtcNow + ProbeRetryDelay;
        throw AppErrors.TicimaxGiftVoucherNotVerified(probeCodes);
    }

    /// <summary>Çeki açar; kodunu ve indirimin sitede görünen hâlini döner.</summary>
    private async Task<(string Code, string? DiscountValue)> CreateAsync(
        Guid companyId, TicimaxGiftVoucherRequest request, int discountType, CancellationToken cancellationToken)
    {
        var code = await ticimaxService.CreateGiftVoucherAsync(companyId, BuildRequest(request, discountType), cancellationToken);
        var voucher = await ticimaxService.GetGiftVoucherAsync(companyId, code, cancellationToken);
        return (code, voucher?.DiscountValue);
    }

    private static DateTime GetTurkeyNow()
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));

    private static WebHediyeCekiOlusturRequest BuildRequest(TicimaxGiftVoucherRequest request, int discountType)
    {
        return new WebHediyeCekiOlusturRequest
        {
            Kod = $"{request.CodePrefix}{RandomNumberGenerator.GetString(CodeAlphabet, CodeLength)}",
            UyeID = request.MemberId,
            UyeAdi = request.MemberName ?? string.Empty,
            IndirimTipi = discountType,
            IndirimDegeri = (double)request.Value,
            KullanimSayisi = request.UsageCount,
            UyeMaksimumKullanimSayisi = request.UsageCount,
            MinimumUrunTutari = (double)request.MinimumAmount,
            MinTutarKosuldaGecerli = request.MinimumAmount > 0,
            IndirimliUrunleKullanilabilir = request.AllowDiscountedProducts,
            BaskaKampanyalarlaBilestirilebilir = request.IsCombinable,
            BirlestirilebilirKampanyalar = [],
            KargoUcretsiz = request.HasFreeShipping,
            KategoriId = request.CategoryId,
            MarkaID = request.BrandId,
            TarihBaslagic = GetTurkeyNow().Date,
            TarihBitis = request.ValidUntil.Date.AddDays(1).AddSeconds(-1),
            WebAktif = request.IsWebActive,
            MobilAktif = request.IsMobileActive,
            AndroidAktif = request.IsAndroidActive,
            IOSAktif = request.IsIosActive
        };
    }

    /// <summary>Sitenin metin olarak döndüğü indirim ("250", "250,00 TL", "%10") istenen değerde ve türde mi; işaretsiz değer tutardır.</summary>
    private static bool IsDiscount(string? discountValue, bool isPercent, decimal expected)
    {
        if (string.IsNullOrWhiteSpace(discountValue) || discountValue.Contains('%') != isPercent)
            return false;

        var number = new string(discountValue.Where(c => char.IsDigit(c) || c is ',' or '.').ToArray());
        return new[] { TurkishCulture, CultureInfo.InvariantCulture }.Any(culture =>
            decimal.TryParse(number, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, culture, out var value)
            && Math.Abs(value - expected) < 0.01m);
    }
}
