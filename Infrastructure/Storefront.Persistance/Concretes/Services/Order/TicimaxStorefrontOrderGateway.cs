using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Common;
using TicimaxOrderService;
using CustomerApi = TicimaxCustomerService;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Ticimax'e üye (UyeServis.SaveUye), adres (SaveUyeAdres) ve sipariş (SiparisServis.SaveSiparis) yazar.
/// Çağrılar ExtensionRequestLogs'a yazılır; kayda kişisel veri (ad, telefon, adres) girmez, yalnız kimlikler ve tutarlar.
/// Ticimax sipariş toplamını UrunTutari + UrunTutariKdv olarak hesaplar: satır Tutar = KDV hariç birim fiyat, KdvTutari = birim
/// KDV; ikisinin toplamı müşterinin gördüğü KDV dahil fiyattır. Ödeme tutarı KDV dahil gönderilir.
/// </summary>
public class TicimaxStorefrontOrderGateway(
    IMarketplaceCredentialProvider credentialProvider,
    ITicimaxService ticimaxService,
    StorefrontGatewayRequestLog requestLog,
    ILogger<TicimaxStorefrontOrderGateway> logger) : IStorefrontOrderGateway, IStorefrontOrderCancelGateway, IStorefrontSiteCartGateway
{
    /// <summary>
    /// Firma kaynak seçmediyse siparişin Ticimax'teki kaynağı; siparişi Ticimax'ten alan sistemler (Nebim) kaynağı buradan
    /// okur. E-Ticaret SMS bu kaynağı <c>dbo.OrderSmsProviderChannels</c>'ta "bgzhub" anahtarıyla tanır: değişirse orada da
    /// tanımlanmalıdır, yoksa asistanın siparişlerine SMS gitmez (firmanın seçtiği kaynağı widget ayarından okur).
    /// </summary>
    private const string OrderSource = "BGZHUB";
    /// <summary>Sipariş kaynakları ve durum adları sitenin son siparişlerinden çıkarılır: en fazla bu kadar gün ve sayfa.</summary>
    private const int SourceScanDays = 90;
    private const int SourceScanPageSize = 100;
    private const int SourceScanMaxPages = 3;
    private const string CountryName = "Türkiye";
    /// <summary>Telefonla arananlar arasında en fazla bu kadar üyeye bakılır.</summary>
    private const int MaxMemberMatches = 20;
    /// <summary>Aynı numarayla birden çok üyelik varsa en çok bu kadarına bakılır.</summary>
    private const int MaxMemberCandidates = 5;
    /// <summary>Ziyaretçi beklerken yapılan okumalar: site yavaşsa sohbet bekletilmez, üye bulunamamış gibi devam edilir.</summary>
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan StateTimeout = TimeSpan.FromSeconds(30);

    /// <summary>WebSiparis.Durum: Ön Sipariş, Onay Bekliyor, Ödeme Bekliyor.</summary>
    private static readonly int[] AwaitingPaymentStatuses = [0, 1, 3];

    /// <summary>WebSiparis.Durum: İptal, İade, Silinmiş, İade Ödemesi Yapıldı, Teslim Öncesi İptal.</summary>
    private static readonly int[] ClosedStatuses = [8, 9, 10, 13, 14];

    /// <summary>
    /// Mağazanın iptaline izin verebildiği durumlar. Adlar Ticimax'in kendi durum adlarıdır; mağaza müşteriye başka ad gösterebilir
    /// (<see cref="GetCancelStatusSiteNamesAsync"/>). Yeni gelen siparişin kodu 0'dır: Ticimax "Ön sipariş" der, mağazalar "Sipariş
    /// alındı" diye bilir; o adla yazılır.
    /// </summary>
    private static readonly IReadOnlyList<StorefrontCancelStatus> SelectableCancelStatuses =
    [
        CancelStatus(WebSiparisDurumlari.OnSiparis, "Sipariş alındı", isRecommended: true, "Yeni gelen sipariş. Ticimax'teki adı: Ön sipariş"),
        CancelStatus(WebSiparisDurumlari.OnayBekliyor, "Onay bekliyor", isRecommended: true),
        CancelStatus(WebSiparisDurumlari.Onaylandi, "Onaylandı", isRecommended: true),
        CancelStatus(WebSiparisDurumlari.OdemeBekliyor, "Ödeme bekliyor", isRecommended: true),
        CancelStatus(WebSiparisDurumlari.Paketleniyor, "Paketleniyor", isRecommended: false),
        CancelStatus(WebSiparisDurumlari.TedarikEdiliyor, "Tedarik ediliyor", isRecommended: false),
    ];

    /// <summary>İptal edilmiş ya da iptali istenmiş siparişin durumları; diğerlerinde (kargoda, teslim, iade) sipariş iptal edilemez.</summary>
    private static readonly Dictionary<string, StorefrontOrderCancelStage> ClosedCancelStages = new(StringComparer.Ordinal)
    {
        [StatusKey((int)WebSiparisDurumlari.IptalTalebi)] = StorefrontOrderCancelStage.CancelRequested,
        [StatusKey((int)WebSiparisDurumlari.Iptal)] = StorefrontOrderCancelStage.Cancelled,
        [StatusKey((int)WebSiparisDurumlari.TeslimOncesiIptal)] = StorefrontOrderCancelStage.Cancelled,
    };

    /// <summary>Tutarı teslimatta alınan ödeme tipleri (Kapıda Nakit, Kapıda Kredi Kartı, Mağazada Öde); onaylı olsa da para alınmamıştır.</summary>
    private static readonly int[] PayOnDeliveryTypes = [2, 3, 27];

    /// <summary>
    /// Ticimax'in ödeme tipi kodları (WebSiparisOdeme.OdemeTipi; bkz. Extension TicimaxPaymentTypeMap):
    /// 1 Havale, 2 Kapıda Ödeme (Nakit), 3 Kapıda Ödeme (Kredi Kartı). Eklenti için eşleme girilirse o kullanılır. Kartla ödemede
    /// sipariş sitenin ödeme sayfasında verilir (<see cref="SupportsSiteCheckout"/>), buradan yazılmaz.
    /// </summary>
    private static readonly Dictionary<string, int> DefaultPaymentTypes = new(StringComparer.Ordinal)
    {
        [StorefrontCodes.PaymentMethods.BankTransfer] = 1,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCash] = 2,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCard] = 3,
    };

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public string DefaultOrderSource => OrderSource;

    /// <inheritdoc />
    public bool IsEnabledByDefault => true;

    /// <inheritdoc />
    public bool UsesPlatformCodes => true;

    /// <inheritdoc />
    public bool CanReadMemberOrders => true;

    /// <inheritdoc />
    public bool SupportsSiteCheckout => true;

    /// <inheritdoc />
    public bool AcceptsNewOrderSource => true;

    /// <inheritdoc />
    public IReadOnlyList<StorefrontCancelStatus> CancelStatuses => SelectableCancelStatuses;

    /// <inheritdoc />
    public bool HasCancelRequestStatus => true;

    /// <summary>Ticimax durum listesi vermez; mağazanın durumlara verdiği adlar son siparişlerden okunur.</summary>
    public async Task<IReadOnlyDictionary<string, string>> GetCancelStatusSiteNamesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => (await ReadRecentOrdersAsync(companyId, cancellationToken))
            .Where(o => !o.IsMarketplace && !string.IsNullOrWhiteSpace(o.SiparisDurumu))
            .GroupBy(o => StatusKey(o.Durum))
            .Where(g => SelectableCancelStatuses.Any(s => s.Code == g.Key))
            .ToDictionary(g => g.Key, g => g.GroupBy(o => o.SiparisDurumu.Trim()).OrderByDescending(n => n.Count()).First().Key);

    private async Task<List<WebSiparis>> ReadRecentOrdersAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var startDate = DateTime.Now.AddDays(-SourceScanDays);
        var orders = new List<WebSiparis>();
        for (var page = 1; page <= SourceScanMaxPages; page++)
        {
            var batch = await ticimaxService.SearchOrdersAsync(companyId,
                new TicimaxOrderSearchQuery(StartDate: startDate, Page: page, PageSize: SourceScanPageSize), cancellationToken);
            orders.AddRange(batch);
            if (batch.Count < SourceScanPageSize)
                break;
        }
        return orders;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        // Ticimax kaynak listesi vermez; kaynaklar siparişlerden okunur.
        var orders = await ReadRecentOrdersAsync(companyId, cancellationToken);

        // Pazaryeri kaynağı önerilmez: sohbetten verilen sipariş o pazaryerinden gelmiş gibi görünürdü.
        return orders
            .Where(o => !o.IsMarketplace && !string.IsNullOrWhiteSpace(o.SiparisKaynagi))
            .GroupBy(o => o.SiparisKaynagi.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Key)
            .ToList();
    }

    /// <inheritdoc />
    public int? GetDefaultPaymentType(string paymentMethodCode)
        => DefaultPaymentTypes.TryGetValue(paymentMethodCode, out var type) ? type : null;

    /// <inheritdoc />
    public async Task<string?> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default)
    {
        if (int.TryParse(knownExternalId, out var knownId) && knownId > 0)
            return knownId.ToString(CultureInfo.InvariantCulture);

        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));
        var phone = ToTicimaxPhone(customer.MobilePhone);

        // E-postası olmayan müşteri (sitedeki üyeden tanınan) yalnız telefonuyla aranır: boş e-postayla arama e-postası
        // olmayan başka üyeleri de getirebilir.
        if (string.IsNullOrWhiteSpace(customer.Email)
            && await FindMemberByPhoneAsync(companyId, customer.MobilePhone, cancellationToken) is { } known)
            return known.ExternalId;

        // Aynı telefon / e-postayla açılmış üye varsa o kullanılır (çift üye açılmaz).
        List<int> existing = string.IsNullOrWhiteSpace(customer.Email)
            ? []
            : await CallAsync(companyId, "storefront_find_member", new { hasEmail = true }, async () =>
            {
                var ids = await client.SelectUyeIdByMailOrTelAsync(code, customer.Email, phone, null) ?? [];
                return ids.Where(id => id > 0).OrderBy(id => id).ToList();
            }, ids => new { ids });
        if (existing.Count > 0)
            return (await PickExistingMemberAsync(companyId, existing, customer.MobilePhone, cancellationToken)).ToString(CultureInfo.InvariantCulture);

        var now = DateTime.Now;
        var member = new CustomerApi.Uye
        {
            ID = 0,
            Isim = customer.FirstName,
            Soyisim = customer.LastName,
            Mail = customer.Email ?? string.Empty,
            CepTelefonu = phone,
            Aktif = true,
            Onay = true,
            OnayTarihi = now,
            UyelikTarihi = now,
            DuzenlemeTarihi = now,
            SonGirisTarihi = now,
            IzinGuncellemeTarihi = now,
            // Doğum tarihi sorulmaz; Ticimax boş tarihi kabul etmediği için nötr bir değer gönderilir.
            DogumTarihi = new DateTime(1900, 1, 1),
            MailIzin = false,
            SmsIzin = false,
        };
        var settings = new CustomerApi.UyeAyar
        {
            IsimGuncelle = true,
            MailGuncelle = true,
            CepTelefonuGuncelle = true,
            OnayGuncelle = true,
            UyelikTarihiGuncelle = true,
            // Şifreyi Ticimax üretir; ziyaretçi gerekirse sitede "şifremi unuttum" ile belirler.
            UyeSifreyiKendiOlustursun = true,
        };

        var memberId = await CallAsync(companyId, "storefront_save_member", new { memberId = 0 },
            () => client.SaveUyeAsync(code, member, settings), id => new { memberId = id });
        if (memberId <= 0)
            throw new InvalidOperationException("Ticimax üye kaydı kimlik dönmedi.");

        return memberId.ToString(CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl, timeout ?? LookupTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));

        // Sitede numara 5XX…, 05XX… ya da +90… yazılmış olabilir: önce 10 hane, bulunamazsa başında 0 ile aranır.
        foreach (var phone in new[] { mobilePhone, ToTicimaxPhone(mobilePhone) })
        {
            cancellationToken.ThrowIfCancellationRequested();
            var members = await CallAsync(companyId, "storefront_find_member_by_phone", new { },
                async () => await client.SelectUyelerAsync(code, BuildMemberFilter(phone: phone), MemberPaging) ?? [],
                found => new { found.Length });

            // Servisin araması geniş olabilir; yalnız numarası birebir aynı olan üye kabul edilir.
            if (await PickMemberAsync(companyId, members.Where(m => IsActiveWithPhone(m, mobilePhone)), cancellationToken) is { } match)
                return new StorefrontGatewayMember(match.ID.ToString(CultureInfo.InvariantCulture), match.Isim, match.Soyisim, match.Mail);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<bool> IsMemberPhoneAsync(Guid companyId, string externalCustomerId, string mobilePhone, CancellationToken cancellationToken = default)
        => IsActiveWithPhone(await ReadMemberAsync(companyId, ParseId(externalCustomerId, "üye"), cancellationToken), mobilePhone);

    /// <summary>Üyeyi kimliğiyle okur; yoksa null.</summary>
    private async Task<CustomerApi.Uye?> ReadMemberAsync(Guid companyId, int memberId, CancellationToken cancellationToken)
    {
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl, LookupTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));
        var members = await CallAsync(companyId, "storefront_get_member", new { memberId },
            async () => await client.SelectUyelerAsync(code, BuildMemberFilter(memberId: memberId), MemberPaging) ?? [],
            found => new { found.Length });
        return members.FirstOrDefault(m => m?.ID == memberId);
    }

    /// <summary>
    /// Aynı numarayla açılmış üyeliklerden kayıtlı adresi olan, en son giriş yapılan; hiçbirinin adresi yoksa en son giriş
    /// yapılan. Üye yoksa null. Adresler okunamazsa en son giriş yapılan kullanılır.
    /// </summary>
    private async Task<CustomerApi.Uye?> PickMemberAsync(Guid companyId, IEnumerable<CustomerApi.Uye> members, CancellationToken cancellationToken)
    {
        var candidates = members
            .OrderByDescending(m => m.SonGirisTarihi)
            .ThenByDescending(m => m.ID)
            .Take(MaxMemberCandidates)
            .ToList();
        if (candidates.Count <= 1)
            return candidates.FirstOrDefault();

        try
        {
            foreach (var member in candidates)
            {
                if ((await GetMemberAddressesAsync(companyId, member.ID.ToString(CultureInfo.InvariantCulture), cancellationToken)).Count > 0)
                    return member;
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront üyeliklerinin adresleri okunamadı, en son giriş yapılan üye kullanılıyor. Company={CompanyId}", companyId);
        }

        return candidates[0];
    }

    /// <summary>
    /// E-posta ya da telefonla bulunan üyelerden siparişin açılacağı üye: telefonu müşterininkiyle aynı olan tercih edilir;
    /// yoksa (yalnız e-postayla eşleşti) ya da üyeler okunamazsa ilk açılan üye.
    /// </summary>
    private async Task<int> PickExistingMemberAsync(Guid companyId, IReadOnlyList<int> memberIds, string mobilePhone, CancellationToken cancellationToken)
    {
        if (memberIds.Count == 1)
            return memberIds[0];

        try
        {
            var members = new List<CustomerApi.Uye>();
            foreach (var id in memberIds.Take(MaxMemberCandidates))
            {
                if (await ReadMemberAsync(companyId, id, cancellationToken) is { } member && IsActiveWithPhone(member, mobilePhone))
                    members.Add(member);
            }

            return (await PickMemberAsync(companyId, members, cancellationToken))?.ID ?? memberIds[0];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront müşterisinin üyelikleri okunamadı, ilk üye kullanılıyor. Company={CompanyId}", companyId);
            return memberIds[0];
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default)
    {
        var memberId = ParseId(externalCustomerId, "üye");
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl, LookupTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));

        var addresses = await CallAsync(companyId, "storefront_get_member_addresses", new { memberId },
            async () => await client.SelectUyeAdresAsync(code, -1, memberId) ?? [],
            found => new { found.Length });

        return addresses
            .Where(a => a is { ID: > 0, Aktif: true } && (a.UyeId == 0 || a.UyeId == memberId) && StorefrontGatewayRules.IsDomestic(a.Ulke)
                && !string.IsNullOrWhiteSpace(a.Adres) && !string.IsNullOrWhiteSpace(a.Sehir) && !string.IsNullOrWhiteSpace(a.Ilce))
            .OrderByDescending(a => a.ID)
            .Select(a => new StorefrontGatewaySavedAddress(
                a.ID.ToString(CultureInfo.InvariantCulture),
                a.Tanim,
                a.AliciAdi,
                a.AliciTelefon,
                a.Sehir,
                a.Ilce,
                a.Adres,
                a.PostaKodu))
            .ToList();
    }

    /// <summary>Ticimax int filtrelerinde -1 "tümü" demektir.</summary>
    private static CustomerApi.UyeFiltre BuildMemberFilter(string phone = "", int memberId = -1) => new()
    {
        Aktif = -1,
        AlisverisYapti = -1,
        Cinsiyet = -1,
        IlID = -1,
        IlceID = -1,
        MailIzin = -1,
        SmsIzin = -1,
        UyeID = memberId,
        Mail = string.Empty,
        MusteriKodu = string.Empty,
        Telefon = phone,
    };

    /// <summary>UyeSayfalama 0 tabanlı SayfaNo kullanır.</summary>
    private static CustomerApi.UyeSayfalama MemberPaging => new()
    {
        SayfaNo = 0,
        KayitSayisi = MaxMemberMatches,
        SiralamaDegeri = "ID",
        SiralamaYonu = "DESC",
    };

    private static bool IsActiveWithPhone(CustomerApi.Uye? member, string mobilePhone)
        => member is { ID: > 0, Aktif: true } && (StorefrontGatewayRules.IsSamePhone(member.CepTelefonu, mobilePhone) || StorefrontGatewayRules.IsSamePhone(member.Telefon, mobilePhone));

    /// <inheritdoc />
    public async Task<string?> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default)
    {
        var memberId = ParseId(externalCustomerId, "üye");
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));

        var request = new CustomerApi.UyeAdres
        {
            ID = 0,
            UyeId = memberId,
            Tanim = address.Title,
            AliciAdi = address.RecipientName,
            AliciTelefon = ToTicimaxPhone(address.RecipientPhone),
            Adres = address.AddressLine,
            Sehir = address.City,
            Ilce = address.District,
            Ulke = string.IsNullOrWhiteSpace(address.CountryName) ? CountryName : address.CountryName,
            PostaKodu = address.ZipCode ?? string.Empty,
            Aktif = true,
            IsKurumsal = false,
        };

        var addressId = await CallAsync(companyId, "storefront_save_member_address", new { memberId },
            () => client.SaveUyeAdresAsync(code, request), id => new { addressId = id });
        if (addressId <= 0)
            throw new InvalidOperationException("Ticimax adres kaydı kimlik dönmedi.");

        return addressId.ToString(CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default)
    {
        var memberId = ParseId(order.ExternalCustomerId, "üye");
        var shippingAddressId = ParseId(order.ShippingAddressExternalId, "teslimat adresi");
        var billingAddressId = ParseId(order.BillingAddressExternalId, "fatura adresi");
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new SiparisServisClient(CreateBinding(siteUrl), new EndpointAddress(BuildEndpoint(siteUrl, "SiparisServis.svc")));

        var lines = order.Lines.Select(l =>
        {
            var unitVat = l.VatRate > 0 ? Math.Round(l.UnitPrice - l.UnitPrice / (1 + l.VatRate / 100), 2, MidpointRounding.AwayFromZero) : 0;
            return new { Line = l, UnitVat = unitVat, UnitPriceExcludingVat = l.UnitPrice - unitVat };
        }).ToList();
        var vatTotal = lines.Sum(x => x.UnitVat * x.Line.Quantity);
        var now = DateTime.Now;
        var phone = ToTicimaxPhone(order.Customer.MobilePhone);
        var address = order.ShippingAddress;
        var sourceName = string.IsNullOrWhiteSpace(order.SourceName) ? OrderSource : order.SourceName.Trim();

        var request = new WebSiparisSaveRequest
        {
            UyeId = memberId,
            UyeAdi = $"{order.Customer.FirstName} {order.Customer.LastName}".Trim(),
            UyeCep = phone,
            UyeMail = order.Customer.Email ?? string.Empty,
            KargoAdresId = shippingAddressId,
            FaturaAdresId = billingAddressId,
            TeslimatAdres = new WebTeslimatAdres
            {
                AliciAdi = address.RecipientName,
                AliciTelefon = ToTicimaxPhone(address.RecipientPhone),
                Adres = address.AddressLine,
                Il = address.City,
                Ilce = address.District,
                Ulke = address.CountryName,
                PostaKodu = address.ZipCode ?? string.Empty,
            },
            FaturaAdres = new WebFaturaAdres
            {
                AliciTelefon = ToTicimaxPhone(address.RecipientPhone),
                Adres = address.AddressLine,
                Il = address.City,
                Ilce = address.District,
                Ulke = address.CountryName,
                PostaKodu = address.ZipCode ?? string.Empty,
                isKurumsal = false,
            },
            KargoFirmaId = order.ShippingCompanyExternalId ?? 0,
            // Kargo ücreti KDV dahil yazılır: Ticimax siparişin toplamını ToplamTutar + ToplamKdv + KargoTutari olarak verir.
            KargoTutari = (double)order.ShippingTotal,
            // Ürün satırları indirimsiz yazılır; kuponun indirimi siparişin kendi alanındadır.
            IndirimTutari = (double)order.DiscountTotal,
            HediyeCeki = order.CouponCode,
            // Kayıt ISO kodu ister (TRY); "TL" "Para Birimi Bulunamadı" ile reddedilir (sipariş listesi ise TL döner).
            ParaBirimi = order.CurrencyCode.ToUpperInvariant(),
            SiparisKaynagi = sourceName,
            SiparisNotu = BuildNote(order),
            SmsGonder = false,
            TeslimatTarihi = now,
            Urunler = lines.Select(x => new WebSiparisSaveUrun
            {
                UrunID = ParseId(x.Line.ExternalVariantId, "ürün"),
                Adet = x.Line.Quantity,
                Tutar = (double)x.UnitPriceExcludingVat,
                KdvOrani = (double)x.Line.VatRate,
                KdvTutari = (double)x.UnitVat,
            }).ToList(),
            UrunTutari = (double)(order.ProductTotal - vatTotal),
            UrunTutariKdv = (double)vatTotal,
            Odeme = new WebSiparisSaveOdeme
            {
                OdemeTipi = order.Payment.ExternalPaymentType,
                OdemeSecenekID = order.Payment.ExternalPaymentOptionId ?? 0,
                HavaleHesapID = order.Payment.ExternalBankAccountId ?? 0,
                // Tahsil edilecek tutar kargo ve kapıda ödeme ücretini de içerir; ücretler ayrıca kendi alanlarında bildirilir.
                Tutar = (double)order.GrandTotal,
                KapidaOdemeTutari = (double)order.Payment.Fee,
                OdemeDurumu = (int)PaymentStatusOf(order.Payment),
                OdemeNotu = string.Empty,
                Tarih = now,
            },
        };

        var logRequest = new
        {
            memberId,
            shippingAddressId,
            billingAddressId,
            paymentType = order.Payment.ExternalPaymentType,
            paymentFee = order.Payment.Fee,
            shipping = order.ShippingTotal,
            coupon = order.CouponCode,
            discount = order.DiscountTotal,
            total = order.GrandTotal,
            vatTotal,
            source = sourceName,
            lines = order.Lines.Select(l => new { variantId = l.ExternalVariantId, l.Quantity, l.UnitPrice }),
        };

        // Bağlantı hatası burada fırlatılır ve çağırana ulaşır: sipariş oluşmuş olabilir, tekrar gönderilmez.
        var response = await CallAsync(companyId, "storefront_save_order", logRequest,
            () => client.SaveSiparisAsync(code, request),
            r => new
            {
                orderId = r?.SiparisDetayi?.ID,
                orderNumber = r?.SiparisDetayi?.SiparisNo,
                errors = GetOrderErrors(r),
            },
            GetOrderRejection);

        var errors = GetOrderErrors(response);
        var detail = response?.SiparisDetayi;
        if (detail is { ID: > 0 })
            return new StorefrontGatewayOrderResult(true, detail.ID.ToString(CultureInfo.InvariantCulture), detail.SiparisNo, null);

        if (errors.Count > 0)
            return new StorefrontGatewayOrderResult(false, null, null, string.Join(" ", errors));

        // Ne hata ne sipariş döndü: sonuç belirsizdir.
        throw new InvalidOperationException("Ticimax sipariş kaydı sonuç dönmedi.");
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default)
    {
        var orderId = ParseId(externalOrderId, "sipariş");
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = CreateOrderClient(siteUrl);

        var orders = await CallAsync(companyId, "storefront_get_order_state", new { orderId },
            async () => await client.SelectSiparisAsync(code, BuildOrderFilter(orderId), SingleOrderPaging) ?? [],
            found => new { found.Count });

        return orders.FirstOrDefault(o => o.ID == orderId) is { } order ? ToState(order) : null;
    }

    internal static StorefrontGatewayOrderState ToState(WebSiparis order) => new(
        IsPaid: order.Odemeler?.Any(p => p.Onaylandi == (int)WebOdemeDurumlari.Onaylandi) == true,
        IsClosed: ClosedStatuses.Contains(order.Durum),
        IsAwaitingPayment: AwaitingPaymentStatuses.Contains(order.Durum));

    /// <inheritdoc />
    public StorefrontOrderCancelStage GetCancelStage(string statusKey, bool hasTrackingNumber)
        => StorefrontCancelStages.Resolve(statusKey, hasTrackingNumber, SelectableCancelStatuses, ClosedCancelStages);

    private static string StatusKey(int statusCode) => statusCode.ToString(CultureInfo.InvariantCulture);

    private static StorefrontCancelStatus CancelStatus(WebSiparisDurumlari status, string name, bool isRecommended, string? note = null)
        => new(StatusKey((int)status), name, isRecommended, note);

    /// <inheritdoc />
    public async Task<StorefrontGatewayCancelResult?> CancelOrderAsync(Guid companyId, StorefrontGatewayCancelRequest request, CancellationToken cancellationToken = default)
    {
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        if (await FindOrderByNumberAsync(companyId, siteUrl, code, request.OrderNumber) is not { } order)
            return null;

        var stage = request.Restrict(StatusKey(order.Durum), CancelStageOf(order));
        if (stage != StorefrontOrderCancelStage.Cancellable)
            return ToCancelResult(order, stage, isChanged: false);

        // Yazma başladıktan sonra ziyaretçi sayfayı kapatsa da sonucu okunur.
        var target = request.IsRequestOnly ? WebSiparisDurumlari.IptalTalebi : WebSiparisDurumlari.Iptal;
        try
        {
            await SetCancelStatusAsync(companyId, siteUrl, code, order, target);
        }
        catch (Exception ex) when (ex is CommunicationException or TimeoutException)
        {
            // Cevap gelmese de durum değişmiş olabilir; sitedeki hâline bakılır.
            var current = await FindOrderByNumberAsync(companyId, siteUrl, code, request.OrderNumber);
            if (current?.Durum != (int)target)
                throw;
        }

        return ToCancelResult(
            order, request.IsRequestOnly ? StorefrontOrderCancelStage.CancelRequested : StorefrontOrderCancelStage.Cancelled, isChanged: true);
    }

    private async Task SetCancelStatusAsync(Guid companyId, string siteUrl, string code, WebSiparis order, WebSiparisDurumlari target)
    {
        using var client = CreateOrderClient(siteUrl);
        var response = await CallAsync(companyId, "storefront_cancel_order",
            new { orderId = order.ID, orderNumber = order.SiparisNo, previousStatus = order.Durum, status = target.ToString() },
            () => client.SetSiparisDurumAsync(code, new SetSiparisDurumRequest
            {
                SiparisID = order.ID,
                SiparisNo = order.SiparisNo,
                Durum = target,
                // Boş gönderilirse siparişteki bilgi silinebilir; sitedeki değer geri yazılır.
                KargoTakipNo = order.KargoTakipNo ?? string.Empty,
                KargoTakipLink = order.KargoTakipLink ?? string.Empty,
                MailBilgilendir = false,
                // Talep siparişi iptal etmez, stok değişmez; iptalde stok sitenin kendi kuralıyla geri döner.
                PreventStockOperation = target == WebSiparisDurumlari.IptalTalebi,
            }),
            r => new { isError = r?.IsError },
            GetStatusRejection);

        if (GetStatusRejection(response) is { } rejection)
            throw new InvalidOperationException($"Ticimax sipariş iptalini kabul etmedi: {rejection}");
    }

    private static string? GetStatusRejection(SetSiparisDurumResponse? response) => response switch
    {
        null => "Cevap boş döndü.",
        { IsError: true } => string.IsNullOrWhiteSpace(response.ErrorMessage) ? "Neden belirtilmedi." : response.ErrorMessage,
        _ => null,
    };

    /// <summary>Pazaryerinden aktarılmış siparişin iptali o pazaryerinden yapılır.</summary>
    private StorefrontOrderCancelStage CancelStageOf(WebSiparis order) => order.IsMarketplace
        ? StorefrontOrderCancelStage.NotCancellable
        : GetCancelStage(StatusKey(order.Durum), !string.IsNullOrWhiteSpace(order.KargoTakipNo));

    private static StorefrontGatewayCancelResult ToCancelResult(WebSiparis order, StorefrontOrderCancelStage stage, bool isChanged) => new(
        stage,
        isChanged,
        IsPaid: order.Odemeler?.Any(p => p.Onaylandi == (int)WebOdemeDurumlari.Onaylandi && !PayOnDeliveryTypes.Contains(p.OdemeTipi)) == true,
        IsExported: order.EntegrasyonAktarildi);

    private async Task<WebSiparis?> FindOrderByNumberAsync(Guid companyId, string siteUrl, string code, string orderNumber)
    {
        using var client = CreateOrderClient(siteUrl);
        var orders = await CallAsync(companyId, "storefront_get_order_by_number", new { orderNumber },
            async () => await client.SelectSiparisAsync(code, BuildOrderFilter(AllOrders, orderNumber), SingleOrderPaging) ?? [],
            found => new { found.Count });

        return orders.FirstOrDefault(o => string.Equals(o.SiparisNo?.Trim(), orderNumber, StringComparison.OrdinalIgnoreCase));
    }

    private static SiparisServisClient CreateOrderClient(string siteUrl)
        => new(CreateBinding(siteUrl, StateTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "SiparisServis.svc")));

    /// <summary>Sitedeki sepetlerin en çok bu kadar sayfası okunur; fazlası varsa liste kesilir (en yeniler gösterilir).</summary>
    private const int SiteCartMaxPages = 10;

    /// <inheritdoc />
    /// <remarks>
    /// SiparisServis.SelectSepet; sepet ve üye kimliği 0 (hepsi). Sayfa numarasının 0'dan mı 1'den mi başladığı belgelenmemiştir:
    /// 0'dan başlanır, sepetler kimliğiyle tekilleştirilir. Next (sonraki sayfa var) false olunca ya da üst üste iki sayfa yeni sepet
    /// getirmeyince (sayfa numarası yok sayılıyorsa) durulur.
    /// </remarks>
    public async Task<StorefrontGatewaySiteCartPage> GetSiteCartsAsync(Guid companyId, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = CreateOrderClient(siteUrl);

        var carts = new Dictionary<int, WebSepet>();
        var pagesWithoutNew = 0;
        var isTruncated = false;
        for (var page = 0; page <= SiteCartMaxPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = await CallAsync(companyId, "storefront_get_site_carts", new { page },
                () => client.SelectSepetAsync(code, 0, 0, from, to, page, string.Empty),
                r => new { count = r?.Sepetler?.Count, next = r?.Next });

            var batch = response?.Sepetler ?? [];
            var added = 0;
            foreach (var cart in batch)
            {
                if (cart is { ID: > 0 } && carts.TryAdd(cart.ID, cart))
                    added++;
            }
            pagesWithoutNew = added > 0 ? 0 : pagesWithoutNew + 1;

            // 1'den başlayan sayfalamada 0. sayfa boş dönebilir: 1. sayfaya yine bakılır.
            if (page == 0 && batch.Count == 0)
                continue;
            if (response?.Next != true || pagesWithoutNew >= 2)
                break;
            if (page == SiteCartMaxPages)
                isTruncated = true;
        }

        var origin = SiteOrigin(siteUrl);
        var result = carts.Values
            .Select(c => ToSiteCart(c, origin))
            .Where(c => c.Lines.Count > 0)
            .OrderByDescending(c => c.Date)
            .ToList();
        return new StorefrontGatewaySiteCartPage(result, isTruncated);
    }

    private static StorefrontGatewaySiteCart ToSiteCart(WebSepet cart, string origin) => new(
        cart.ID.ToString(CultureInfo.InvariantCulture),
        cart.SepetTarihi,
        cart.UyeID > 0 ? cart.UyeID.ToString(CultureInfo.InvariantCulture) : null,
        Blank(cart.UyeAdi),
        Blank(cart.UyeMail),
        (cart.Urunler ?? [])
            .Where(l => l is { Adet: > 0 })
            .Select(l => new StorefrontGatewaySiteCartLine(
                l.UrunKartiID > 0 ? l.UrunKartiID.ToString(CultureInfo.InvariantCulture) : null,
                Blank(l.UrunAdi) ?? "Ürün",
                Blank(l.StokKodu),
                AbsoluteUrl(origin, l.SpotResim),
                (decimal)l.Adet,
                SiteCartUnitPrice(l),
                Blank(l.ParaBirimi)))
            .ToList());

    /// <summary>
    /// KDV dahil birim fiyat. Ticimax sepetteki fiyatı KDV hariç verir (UrunSepetFiyati; sepet fiyatı yoksa Fiyati); oran varsa
    /// KDV eklenir. Oran 0,20 gibi kesirli gelirse yüzdeye çevrilir.
    /// </summary>
    private static decimal SiteCartUnitPrice(WebSepetUrun line)
    {
        var price = (decimal)(line.UrunSepetFiyati > 0 ? line.UrunSepetFiyati : line.Fiyati);
        var rate = (decimal)line.KDVOrani;
        if (rate is > 0 and < 1)
            rate *= 100;
        return rate > 0 ? Math.Round(price * (1 + rate / 100), 2, MidpointRounding.AwayFromZero) : price;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Sitenin kökü (https://alanadi.com); görsel adresi göreli gelirse önüne eklenir.</summary>
    private static string SiteOrigin(string siteUrl)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";
        return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : normalized.TrimEnd('/');
    }

    private static string? AbsoluteUrl(string origin, string? path)
    {
        var value = Blank(path);
        if (value is null)
            return null;
        if (value.StartsWith("//", StringComparison.Ordinal))
            return "https:" + value;
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return value;
        return $"{origin}/{value.TrimStart('/')}";
    }

    /// <summary>Ticimax int filtrelerinde -1 "tümü" demektir.</summary>
    private const int AllOrders = -1;

    private static WebSiparisFiltre BuildOrderFilter(int orderId, string orderNumber = "") => new()
    {
        SiparisID = orderId,
        EntegrasyonAktarildi = -1,
        EntegrasyonParams = new WebSiparisEntegrasyon { EntegrasyonParamsAktif = true },
        IptalEdilmisUrunler = true,
        OdemeDurumu = -1,
        OdemeTipi = -1,
        SiparisDurumu = -1,
        TedarikciID = -1,
        UyeID = -1,
        SiparisNo = orderNumber,
        UrunGetir = false,
        OdemeGetir = true,
    };

    private static WebSiparisSayfalama SingleOrderPaging => new()
    {
        BaslangicIndex = 0,
        KayitSayisi = 1,
        SiralamaDegeri = "ID",
        SiralamaYonu = "DESC",
    };

    /// <summary>
    /// Ödemenin Ticimax'teki onay durumu. Mağazanın kontrol edeceği ödeme (havale) onay bekler; kapıda ödemede beklenecek
    /// bir ödeme yoktur, sipariş onaylı açılır.
    /// </summary>
    private static WebOdemeDurumlari PaymentStatusOf(StorefrontGatewayPayment payment)
        => payment.IsCashOnDelivery ? WebOdemeDurumlari.Onaylandi : WebOdemeDurumlari.OnayBekliyor;

    private static string BuildNote(StorefrontGatewayOrder order)
    {
        var parts = new[]
        {
            order.CouponCode is { } coupon ? $"[Kupon {coupon}: {order.DiscountTotal.ToString("N2", CultureInfo.GetCultureInfo("tr-TR"))} TL indirim]" : null,
            order.Note,
        };
        return string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private async Task<(string SiteUrl, string Code)> GetCredentialsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return (credentials.Require("siteurl"), credentials.Require("web_service_code"));
    }

    /// <summary>
    /// Yazma çağrısını süresiyle birlikte ExtensionRequestLogs'a yazar (okumalar, örn. üye arama, yazılmaz); hata çağırana
    /// aynen fırlatılır.
    /// <paramref name="rejection"/> cevapta Ticimax'in reddini okur: dönen metin varsa çağrı kayıtta başarısız görünür
    /// (sonuç yine çağırana döner).
    /// </summary>
    private async Task<T> CallAsync<T>(Guid companyId, string toolName, object logRequest, Func<Task<T>> call, Func<T, object> logResponse,
        Func<T, string?>? rejection = null)
    {
        var stopwatch = Stopwatch.StartNew();
        T? result = default;
        string? error = null;
        var succeeded = false;
        var answered = false;
        try
        {
            result = await call();
            answered = true;
            error = rejection?.Invoke(result);
            succeeded = error is null;
            return result;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            logger.LogError(ex, "Storefront Ticimax çağrısı başarısız. Company={CompanyId}, Tool={Tool}", companyId, toolName);
            throw;
        }
        finally
        {
            stopwatch.Stop();
            if (ExtensionToolTypes.FromToolName(toolName) == ExtensionToolTypes.Write)
                await requestLog.WriteAsync(companyId, ProviderCode, toolName, logRequest, answered ? logResponse(result!) : null, error, succeeded, stopwatch.ElapsedMilliseconds);
        }
    }

    private static List<string> GetOrderErrors(WebSiparisSaveResponse? response)
        => response?.Messages?.Where(m => m.IsError).Select(m => m.ErrorMessage).Where(m => !string.IsNullOrWhiteSpace(m)).ToList() ?? [];

    /// <summary>Sipariş kimliği dönmediyse reddin metni (Ticimax'in hataları ya da sonuç dönmediği); döndüyse null.</summary>
    private static string? GetOrderRejection(WebSiparisSaveResponse? response)
    {
        if (response?.SiparisDetayi is { ID: > 0 })
            return null;

        var errors = GetOrderErrors(response);
        return errors.Count > 0 ? string.Join(" ", errors) : "Ticimax sipariş kaydı sonuç dönmedi.";
    }

    private static int ParseId(string? value, string label)
        => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : throw new InvalidOperationException($"Ticimax {label} kimliği geçersiz: {value}");

    /// <summary>5XXXXXXXXX → 05XXXXXXXXX (Ticimax panelindeki yazım).</summary>
    private static string ToTicimaxPhone(string phone)
        => phone.StartsWith('0') ? phone : "0" + phone;

    private static string BuildEndpoint(string siteUrl, string servicePath)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";

        return $"{normalized.TrimEnd('/')}/Servis/{servicePath}";
    }

    private static BasicHttpBinding CreateBinding(string siteUrl, TimeSpan? timeout = null)
    {
        var binding = new BasicHttpBinding
        {
            MaxBufferSize = int.MaxValue,
            MaxReceivedMessageSize = int.MaxValue,
            ReaderQuotas = XmlDictionaryReaderQuotas.Max,
            AllowCookies = true,
        };

        // Adres şemasız yazılmışsa https kabul edilir (BuildEndpoint ile aynı kural).
        if (!siteUrl.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            binding.Security.Mode = BasicHttpSecurityMode.Transport;

        if (timeout is { } limit)
        {
            binding.OpenTimeout = limit;
            binding.SendTimeout = limit;
            binding.ReceiveTimeout = limit;
        }

        return binding;
    }
}
