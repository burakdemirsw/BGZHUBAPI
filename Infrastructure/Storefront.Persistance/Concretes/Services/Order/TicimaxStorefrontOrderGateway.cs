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
using TicimaxOrderService;
using CustomerApi = TicimaxCustomerService;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Ticimax'e üye (UyeServis.SaveUye), adres (SaveUyeAdres) ve sipariş (SiparisServis.SaveSiparis) yazar.
/// Çağrılar ExtensionRequestLogs'a yazılır; kayda kişisel veri (ad, telefon, adres) girmez, yalnız kimlikler ve tutarlar.
/// Fiyatlar KDV dahil gönderilir: satır Tutar = KDV dahil birim fiyat, KdvTutari = birim fiyatın içindeki KDV.
/// </summary>
public class TicimaxStorefrontOrderGateway(
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogRepository requestLogRepository,
    ILogger<TicimaxStorefrontOrderGateway> logger) : IStorefrontOrderGateway
{
    private const string OrderSource = "Web";
    private const string CountryName = "Türkiye";
    private const int MaxResponseLogLength = 4000;
    private const int MaxErrorLogLength = 1000;

    /// <summary>
    /// Ticimax'in ödeme tipi kodları (WebSiparisOdeme.OdemeTipi; bkz. Extension TicimaxPaymentTypeMap):
    /// 1 Havale, 2 Kapıda Ödeme (Nakit), 3 Kapıda Ödeme (Kredi Kartı). Eklenti için eşleme girilirse o kullanılır.
    /// </summary>
    private static readonly Dictionary<string, int> DefaultPaymentTypes = new(StringComparer.Ordinal)
    {
        [StorefrontCodes.PaymentMethods.BankTransfer] = 1,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCash] = 2,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCard] = 3,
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

        // Aynı telefon / e-postayla açılmış üye varsa o kullanılır (çift üye açılmaz).
        var existing = await CallAsync(companyId, "storefront_find_member", new { hasEmail = customer.Email is not null }, async () =>
        {
            var ids = await client.SelectUyeIdByMailOrTelAsync(code, customer.Email ?? string.Empty, phone, null) ?? [];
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
            return new { Line = l, UnitVat = unitVat };
        }).ToList();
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
            SiparisNotu = order.Note ?? string.Empty,
            SmsGonder = false,
            TeslimatTarihi = now,
            Urunler = lines.Select(x => new WebSiparisSaveUrun
            {
                UrunID = ParseId(x.Line.ExternalVariantId, "ürün"),
                Adet = x.Line.Quantity,
                Tutar = (double)x.Line.UnitPrice,
                KdvOrani = (double)x.Line.VatRate,
                KdvTutari = (double)x.UnitVat,
            }).ToList(),
            UrunTutari = (double)order.ProductTotal,
            UrunTutariKdv = (double)lines.Sum(x => x.UnitVat * x.Line.Quantity),
            Odeme = new WebSiparisSaveOdeme
            {
                OdemeTipi = order.Payment.ExternalPaymentType,
                OdemeSecenekID = order.Payment.ExternalPaymentOptionId ?? 0,
                HavaleHesapID = order.Payment.ExternalBankAccountId ?? 0,
                Tutar = (double)order.GrandTotal,
                OdemeDurumu = (int)WebOdemeDurumlari.OnayBekliyor,
                Tarih = now,
            },
        };

        var logRequest = new
        {
            memberId,
            shippingAddressId,
            billingAddressId,
            paymentType = order.Payment.ExternalPaymentType,
            total = order.GrandTotal,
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

    private static BasicHttpBinding CreateBinding(string siteUrl)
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

        return binding;
    }

    private static string? Truncate(string? value, int maxLength)
        => value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
