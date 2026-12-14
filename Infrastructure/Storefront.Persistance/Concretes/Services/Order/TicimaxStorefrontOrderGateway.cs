using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Extension.Application.Repositories;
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
    IExtensionRequestLogRepository requestLogRepository,
    ILogger<TicimaxStorefrontOrderGateway> logger) : IStorefrontOrderGateway
{
    /// <summary>
    /// Siparişin Ticimax'teki kaynağı; siparişi Ticimax'ten alan sistemler (Nebim) kaynağı buradan okur. E-Ticaret SMS bu
    /// kaynağı <c>dbo.OrderSmsProviderChannels</c>'ta "bgzhub" anahtarıyla tanır: değişirse orada da tanımlanmalıdır,
    /// yoksa asistanın siparişlerine SMS gitmez.
    /// </summary>
    private const string OrderSource = "BGZHUB";
    private const string CountryName = "Türkiye";
    private const int MaxResponseLogLength = 4000;
    private const int MaxErrorLogLength = 1000;
    /// <summary>Telefonla arananlar arasında en fazla bu kadar üyeye bakılır.</summary>
    private const int MaxMemberMatches = 20;
    /// <summary>Ziyaretçi beklerken yapılan okumalar: site yavaşsa sohbet bekletilmez, üye bulunamamış gibi devam edilir.</summary>
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan StateTimeout = TimeSpan.FromSeconds(30);

    /// <summary>WebSiparis.Durum: Ön Sipariş, Onay Bekliyor, Ödeme Bekliyor.</summary>
    private static readonly int[] AwaitingPaymentStatuses = [0, 1, 3];

    /// <summary>WebSiparis.Durum: İptal, İade, Silinmiş, İade Ödemesi Yapıldı, Teslim Öncesi İptal.</summary>
    private static readonly int[] ClosedStatuses = [8, 9, 10, 13, 14];

    /// <summary>
    /// Ticimax'in ödeme tipi kodları (WebSiparisOdeme.OdemeTipi; bkz. Extension TicimaxPaymentTypeMap):
    /// 1 Havale, 2 Kapıda Ödeme (Nakit), 3 Kapıda Ödeme (Kredi Kartı), 25 PayTR. Eklenti için eşleme girilirse o kullanılır.
    /// </summary>
    private static readonly Dictionary<string, int> DefaultPaymentTypes = new(StringComparer.Ordinal)
    {
        [StorefrontCodes.PaymentMethods.BankTransfer] = 1,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCash] = 2,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCard] = 3,
        [StorefrontCodes.PaymentMethods.CardOnline] = 25,
    };

    private static readonly JsonSerializerOptions LogJson = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public int? GetDefaultPaymentType(string paymentMethodCode)
        => DefaultPaymentTypes.TryGetValue(paymentMethodCode, out var type) ? type : null;

    /// <inheritdoc />
    public async Task<string> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default)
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
            return existing[0].ToString(CultureInfo.InvariantCulture);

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
    public async Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default)
    {
        var (siteUrl, code) = await GetCredentialsAsync(companyId, cancellationToken);
        using var client = new CustomerApi.UyeServisClient(CreateBinding(siteUrl, LookupTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "UyeServis.svc")));

        // Sitede numara 5XX…, 05XX… ya da +90… yazılmış olabilir: önce 10 hane, bulunamazsa başında 0 ile aranır.
        foreach (var phone in new[] { mobilePhone, ToTicimaxPhone(mobilePhone) })
        {
            cancellationToken.ThrowIfCancellationRequested();
            var members = await CallAsync(companyId, "storefront_find_member_by_phone", new { },
                async () => await client.SelectUyelerAsync(code, BuildPhoneFilter(phone), MemberPaging) ?? [],
                found => new { found.Length });

            // Servisin araması geniş olabilir; yalnız numarası birebir aynı olan üye kabul edilir. Aynı numarayla birden
            // çok üye varsa en son giriş yapılan kullanılır.
            var match = members
                .Where(m => m is { ID: > 0, Aktif: true } && (IsSamePhone(m.CepTelefonu, mobilePhone) || IsSamePhone(m.Telefon, mobilePhone)))
                .OrderByDescending(m => m.SonGirisTarihi)
                .ThenByDescending(m => m.ID)
                .FirstOrDefault();
            if (match is not null)
                return new StorefrontGatewayMember(match.ID.ToString(CultureInfo.InvariantCulture), match.Isim, match.Soyisim, match.Mail);
        }

        return null;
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
            .Where(a => a is { ID: > 0, Aktif: true } && (a.UyeId == 0 || a.UyeId == memberId) && IsDomestic(a.Ulke)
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
    private static CustomerApi.UyeFiltre BuildPhoneFilter(string phone) => new()
    {
        Aktif = -1,
        AlisverisYapti = -1,
        Cinsiyet = -1,
        IlID = -1,
        IlceID = -1,
        MailIzin = -1,
        SmsIzin = -1,
        UyeID = -1,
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

    /// <summary>Sitedeki numara (boşluklu, 0'lı ya da +90'lı olabilir) aranan 5XXXXXXXXX ile aynı mı?</summary>
    private static bool IsSamePhone(string? value, string mobilePhone)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        return digits.Length is >= 10 and <= 14 && digits.EndsWith(mobilePhone, StringComparison.Ordinal)
            && digits[..^mobilePhone.Length] is "" or "0" or "90" or "090" or "0090";
    }

    /// <summary>Sohbetten yalnız yurt içine sipariş verilir; ülkesi yazılmamış adres yurt içi sayılır.</summary>
    private static bool IsDomestic(string? country)
        => StorefrontSearchText.Normalize(country ?? string.Empty).Trim() is "" or "turkiye" or "turkey" or "tr" or "tur" or "turkiye cumhuriyeti";

    /// <inheritdoc />
    public async Task<string> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default)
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
            KargoTutari = 0,
            IndirimTutari = 0,
            // Kayıt ISO kodu ister (TRY); "TL" "Para Birimi Bulunamadı" ile reddedilir (sipariş listesi ise TL döner).
            ParaBirimi = order.CurrencyCode.ToUpperInvariant(),
            SiparisKaynagi = OrderSource,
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
                Tutar = (double)order.GrandTotal,
                OdemeDurumu = (int)PaymentStatusOf(order.Payment),
                OdemeNotu = order.Payment.CardPayment is { } card ? $"PayTR sipariş no: {card.Reference}" : string.Empty,
                Tarih = now,
            },
        };

        var logRequest = new
        {
            memberId,
            shippingAddressId,
            billingAddressId,
            paymentType = order.Payment.ExternalPaymentType,
            cardPayment = order.Payment.CardPayment,
            total = order.GrandTotal,
            vatTotal,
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
        using var client = new SiparisServisClient(CreateBinding(siteUrl, StateTimeout), new EndpointAddress(BuildEndpoint(siteUrl, "SiparisServis.svc")));

        var orders = await CallAsync(companyId, "storefront_get_order_state", new { orderId },
            async () => await client.SelectSiparisAsync(code, BuildOrderFilter(orderId), SingleOrderPaging) ?? [],
            found => new { found.Count });

        return orders.FirstOrDefault(o => o.ID == orderId) is { } order ? ToState(order) : null;
    }

    internal static StorefrontGatewayOrderState ToState(WebSiparis order) => new(
        IsPaid: order.Odemeler?.Any(p => p.Onaylandi == (int)WebOdemeDurumlari.Onaylandi) == true,
        IsClosed: ClosedStatuses.Contains(order.Durum),
        IsAwaitingPayment: AwaitingPaymentStatuses.Contains(order.Durum));

    /// <summary>Ticimax int filtrelerinde -1 "tümü" demektir.</summary>
    private static WebSiparisFiltre BuildOrderFilter(int orderId) => new()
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
        SiparisNo = string.Empty,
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
    /// bir ödeme yoktur, sipariş onaylı açılır. Deneme kart ödemesinde para çekilmedi; sipariş sitede ödenmiş görünmez.
    /// </summary>
    private static WebOdemeDurumlari PaymentStatusOf(StorefrontGatewayPayment payment) => payment switch
    {
        { CardPayment: { } card } => card.IsTest ? WebOdemeDurumlari.OnayBekliyor : WebOdemeDurumlari.Onaylandi,
        { IsCashOnDelivery: true } => WebOdemeDurumlari.Onaylandi,
        _ => WebOdemeDurumlari.OnayBekliyor,
    };

    private static string BuildNote(StorefrontGatewayOrder order)
        => order.Payment.CardPayment is { IsTest: true }
            ? $"[Deneme ödemesi - tahsilat yok] {order.Note}".TrimEnd()
            : order.Note ?? string.Empty;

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
                await WriteLogAsync(companyId, toolName, logRequest, answered ? logResponse(result!) : null, error, succeeded, stopwatch.ElapsedMilliseconds);
        }
    }

    private async Task WriteLogAsync(Guid companyId, string toolName, object request, object? response, string? error, bool succeeded, long durationMs)
    {
        try
        {
            var now = DateTime.UtcNow;
            await requestLogRepository.AddAsync(new ExtensionRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ProviderCode = ProviderCode,
                ToolName = toolName,
                RequestJson = JsonSerializer.Serialize(request, LogJson),
                ResponseJson = Truncate(response is null ? null : JsonSerializer.Serialize(response, LogJson), MaxResponseLogLength),
                IsSuccess = succeeded,
                ErrorMessage = Truncate(error, MaxErrorLogLength),
                RowCount = succeeded ? 1 : 0,
                DurationMs = durationMs,
                CreatedDate = now.AddMilliseconds(-durationMs),
                UpdatedDate = now,
            });
            await requestLogRepository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Log yazılamaması asıl işlemi bozmaz.
            logger.LogWarning(ex, "Storefront Ticimax çağrı logu yazılamadı. Tool={Tool}", toolName);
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

    private static int ParseId(string value, string label)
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

    private static string? Truncate(string? value, int maxLength)
        => value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
