using Application.DTOs.MailSetting;
using Application.DTOs.Ticimax;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using TicimaxOrderService;
using TicimaxProductService;
using Application.Constants;

namespace ExternalServices.Ticimax.Order;

/// <summary>
/// Ticimax sipariş işlemleri servisi.
/// </summary>
public class TicimaxOrderIntegrationService : ITicimaxOrderService
{
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly IIntegrationPropertyValidationService _integrationPropertyValidationService;
    private readonly IOrderRepository _orderRepository;
    private readonly IIntegrationCustomerRepository _integrationCustomerRepository;
    private readonly IMailSettingService _mailSettingService;

    // Property keys are managed via IntegrationConstants enums
    private const string DefaultOdemeSecenekId = "Odeme_Secenek_Id";
    private const string DefaultOdemeTipi = "Odeme_Tipi";

    public TicimaxOrderIntegrationService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        IIntegrationPropertyValidationService integrationPropertyValidationService,
        IOrderRepository orderRepository,
        IIntegrationCustomerRepository integrationCustomerRepository,
        IMailSettingService mailSettingService)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _integrationPropertyValidationService = integrationPropertyValidationService;
        _orderRepository = orderRepository;
        _integrationCustomerRepository = integrationCustomerRepository;
        _mailSettingService = mailSettingService;
    }

    /// <inheritdoc/>
    public async Task<TicimaxSaveOrderResult> SaveOrderToTicimaxAsync(
        Guid integrationUserId,
        Guid companyId,
        Guid orderId)
    {
        var validationResult = await _integrationPropertyValidationService.ValidateRequiredPropertiesAsync(integrationUserId, companyId);
        if (!validationResult.IsValid)
            throw AppErrors.TicimaxApiError(validationResult.ErrorMessage);

        var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId)
            ?? throw AppErrors.TicimaxConnectionNotFound;

        var order = await GetOrderWithDetailsAsync(orderId)
            ?? throw AppErrors.TicimaxOrderNotFound;

        var integrationCustomer = await GetIntegrationCustomerAsync(companyId, integrationUserId, order.CustomerId)
            ?? throw AppErrors.TicimaxCustomerNotRegistered;

        if (string.IsNullOrWhiteSpace(integrationCustomer.CreatedAddressId))
            throw AppErrors.TicimaxCustomerAddressMissing;

        if (!int.TryParse(integrationCustomer.CreatedUserId, out var ticimaxCustomerId))
            throw AppErrors.TicimaxInvalidCustomerId;

        if (!int.TryParse(integrationCustomer.CreatedAddressId, out var addressId) || addressId <= 0)
            throw AppErrors.TicimaxInvalidAddressId;

        var defaultKargoFirmaId = await GetDefaultKargoFirmaIdAsync(companyId, integrationUserId);
        var (odemeSecenekId, odemeTipi) = await GetPaymentSettingsAsync(companyId, integrationUserId);

        var siparisRequest = BuildSiparisRequest(order, ticimaxCustomerId, addressId, defaultKargoFirmaId, odemeSecenekId, odemeTipi);

        using var client = CreateClient(connectionInfo.BaseUrl);
        var response = await client.SaveSiparisAsync(connectionInfo.ClientSecret, siparisRequest);

        if (response.IsError)
            throw AppErrors.TicimaxApiError(response.ErrorMessage ?? "Ticimax sipariş kaydedilemedi");

        var ticimaxOrderId = response.SiparisDetayi?.ID ?? 0;
        var ticimaxOrderNo = response.SiparisDetayi?.SiparisNo;

        await UpdateOrderIntegrationInfoAsync(orderId, ticimaxOrderId, ticimaxOrderNo);

        await SendOrderReceivedMailToUserAsync(order, ticimaxOrderNo);

        return new TicimaxSaveOrderResult(
            TicimaxOrderId: ticimaxOrderId,
            TicimaxOrderNo: ticimaxOrderNo,
            Success: true,
            Message: "Sipariş başarıyla Ticimax'a kaydedildi");
    }

    /// <summary>
    /// Test amaçlı Ticimax çağrısı yapar: son 1 günlük siparişleri çeker.
    /// Veri çekme sırasında hata oluşmazsa true döner.
    /// </summary>
    public async Task<bool> TestTicimaxAsync(Guid integrationUserId, Guid companyId)
    {
        try
        {
            var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId);
            if (connectionInfo is null)
                return false;

            var filtre = new WebSiparisFiltre
            {
                SiparisTarihiBas = DateTime.Now.AddDays(-1),
                SiparisTarihiSon = DateTime.Now,
                EntegrasyonAktarildi = -1,
                EntegrasyonParams = new WebSiparisEntegrasyon
                {
                    AlanDeger = "",
                    Deger = "",
                    EntegrasyonKodu = "",
                    EntegrasyonParamsAktif = true,
                    TabloAlan = "",
                    Tanim = ""
                },
                IptalEdilmisUrunler = true,
                FaturaNo = "",
                OdemeDurumu = -1,
                OdemeTipi = -1,
                SiparisDurumu = -1,
                SiparisID = -1,
                SiparisKaynagi = "",
                SiparisKodu = "",
                TedarikciID = -1,
                UyeID = -1,
                SiparisNo = "",
                UyeTelefon = "",
                UrunGetir = false,
                OdemeGetir = false
            };

            var sayfalama = new WebSiparisSayfalama
            {
                BaslangicIndex = 0,
                KayitSayisi = 1,
                SiralamaDegeri = "id",
                SiralamaYonu = "Desc"
            };

            using var client = CreateClient(connectionInfo.BaseUrl);
            var response = await client.SelectSiparisAsync(connectionInfo.ClientSecret, filtre, sayfalama);

            // Eğer hata fırlatılmadıysa test başarılı
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// IntegrationProperties'den Ticimax bağlantı bilgilerini alır.
    /// </summary>
    private async Task<TicimaxOrderConnectionInfo?> GetConnectionInfoAsync(Guid companyId, Guid integrationUserId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.CompanyId == companyId
                && p.IntegrationUserId == integrationUserId
                && !p.IsBlocked, tracking: false)
            .ToListAsync();

        var clientSecret = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.WebServisKodu.ToKey())?.Value;
        var baseUrl = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.AlanAdi.ToKey())?.Value;

        if (string.IsNullOrWhiteSpace(clientSecret) || string.IsNullOrWhiteSpace(baseUrl))
            return null;

        return new TicimaxOrderConnectionInfo(baseUrl, clientSecret);
    }

    /// <summary>
    /// Varsayılan kargo firma ID'sini alır.
    /// </summary>
    private async Task<int> GetDefaultKargoFirmaIdAsync(Guid companyId, Guid integrationUserId)
    {
        var property = await _integrationPropertyRepository
            .GetWhere(p => p.CompanyId == companyId
                && p.IntegrationUserId == integrationUserId
                && p.Key == IntegrationConstants.IntegrationPropertyKey.KargoFirmaId.ToKey()
                && !p.IsBlocked, tracking: false)
            .FirstOrDefaultAsync();

        if (property is not null && int.TryParse(property.Value, out var kargoFirmaId))
            return kargoFirmaId;

        return 1;
    }

    /// <summary>
    /// Ödeme ayarlarını alır (OdemeSecenekId ve OdemeTipi).
    /// OdemeTipi: 0=Kredi kartı, 1=Havale, 2=Kapıda nakit, 10=Nakit vb.
    /// </summary>
    private async Task<(int OdemeSecenekId, int OdemeTipi)> GetPaymentSettingsAsync(Guid companyId, Guid integrationUserId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.CompanyId == companyId
                && p.IntegrationUserId == integrationUserId
                && (p.Key == DefaultOdemeSecenekId || p.Key == DefaultOdemeTipi)
                && !p.IsBlocked, tracking: false)
            .ToListAsync();

        var odemeSecenekId = 1; // Varsayılan: 1 veya 2 kullanılabilir
        var odemeTipi = 10; // Varsayılan: Nakit

        var secenekProp = properties.FirstOrDefault(p => p.Key == DefaultOdemeSecenekId);
        if (secenekProp is not null && int.TryParse(secenekProp.Value, out var secenekValue))
            odemeSecenekId = secenekValue;

        var tipiProp = properties.FirstOrDefault(p => p.Key == DefaultOdemeTipi);
        if (tipiProp is not null && int.TryParse(tipiProp.Value, out var tipiValue))
            odemeTipi = tipiValue;

        return (odemeSecenekId, odemeTipi);
    }

    /// <summary>
    /// Sipariş bilgilerini OrderItems ve Customer ile birlikte alır.
    /// </summary>
    private async Task<Domain.Entities.Order?> GetOrderWithDetailsAsync(Guid orderId)
    {
        return await _orderRepository
            .GetWhere(o => o.Id == orderId, tracking: false)
            .Include(o => o.User)
            .Include(o => o.Customer)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
            .Include(o => o.OrderPayments)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// IntegrationCustomer kaydını alır.
    /// </summary>
    private async Task<IntegrationCustomer?> GetIntegrationCustomerAsync(Guid companyId, Guid integrationUserId, Guid customerId)
    {
        return await _integrationCustomerRepository
            .GetWhere(ic => ic.CompanyId == companyId
                && ic.IntegrationUserId == integrationUserId
                && ic.CustomerId == customerId, tracking: false)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Ticimax sipariş isteğini oluşturur.
    /// </summary>
    private static WebSiparisSaveRequest BuildSiparisRequest(
        Domain.Entities.Order order,
        int ticimaxCustomerId,
        int addressId,
        int kargoFirmaId,
        int odemeSecenekId,
        int odemeTipi)
    {
        var urunler = order.OrderItems.Select(item => new WebSiparisSaveUrun
        {
            UrunID = item.Product?.ItemIntegrationId ?? 0,
            Adet = item.Quantity,
            Tutar = (double)item.UnitPrice,
            KdvOrani = (double)item.TaxRate,
            KdvTutari = (double)item.TaxTotal,
            Maliyet = 0
        }).ToList();

        var urunTutari = (double)order.OrderItems.Sum(i => i.TotalPrice);
        var urunTutariKdv = (double)order.OrderItems.Sum(i => i.TaxTotal);
        var indirimTutari = (double)order.OrderItems.Sum(i => i.DiscountTotal);

        var firstPayment = order.OrderPayments.FirstOrDefault();

        //Ödeme Durumu Değişkenleri
        //Adı Değer
        //Onay bekliyor 0
        //Onaylandı 1
        //Hatalı 2
        //İade edilmiş 3
        //3
        //İptal edilmiş 4

        var odeme = new WebSiparisSaveOdeme
        {
            OdemeDurumu = 0, // Onaylanmadı
            OdemeTipi = odemeTipi,
            OdemeSecenekID = 0,
            Tutar = urunTutari,
            Tarih = DateTime.Now,
            TaksitSayisi = 1,
            BankaKomisyonu = 0,
            KapidaOdemeTutari = 0,
            OdemeIndirimi = 0,
            OdemeNotu = firstPayment?.Note ?? string.Empty,
            HavaleHesapID = 0
        };

        return new WebSiparisSaveRequest
        {
            UyeId = ticimaxCustomerId,
            FaturaAdresId = addressId,
            KargoAdresId = addressId,
            KargoFirmaId = kargoFirmaId,
            IndirimTutari = indirimTutari,
            KargoTutari = 0,
            ParaBirimi = "TRY",
            SiparisKaynagi = "SellenticAI",
            SiparisNotu = order.Description ?? string.Empty,
            UrunTutari = urunTutari,
            UrunTutariKdv = urunTutariKdv,
            Odeme = odeme,
            Urunler = urunler,
            SiparisTarihi = order.OrderDate.ToDateTime(order.OrderTime),
            MailGonder = false,
            SmsGonder = false,
            StokDusur = true
        };
    }

    /// <summary>
    /// Order tablosundaki IntegrationOrderNo ve IntegrationOrderId değerlerini günceller.
    /// </summary>
    private async Task UpdateOrderIntegrationInfoAsync(Guid orderId, int ticimaxOrderId, string? ticimaxOrderNo)
    {
        var order = await _orderRepository
            .GetWhere(o => o.Id == orderId, tracking: true)
            .FirstOrDefaultAsync();

        if (order is not null)
        {
            order.IntegrationOrderId = ticimaxOrderId.ToString();
            order.IntegrationOrderNo = ticimaxOrderNo ?? string.Empty;
            await _orderRepository.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Başarısız sonuç oluşturur.
    /// </summary>
    private static TicimaxSaveOrderResult CreateFailedResult(string message)
    {
        return new TicimaxSaveOrderResult(
            TicimaxOrderId: 0,
            TicimaxOrderNo: null,
            Success: false,
            Message: message);
    }

    /// <summary>
    /// Sipariş Ticimax'a kaydedildikten sonra siparişi oluşturan kullanıcıya bildirim maili gönderir.
    /// Mail gönderilemezse sipariş akışı engellenmez.
    /// </summary>
    private async Task SendOrderReceivedMailToUserAsync(Domain.Entities.Order order, string? ticimaxOrderNo)
    {
        try
        {
            var user = order.User;
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
                return;

            var allSettings = await _mailSettingService.GetAllAsync();
            var defaultSetting = allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
            if (defaultSetting is null)
                return;

            var orderTotal = order.OrderItems.Sum(i => i.TotalPrice);
            var customerName = order.Customer?.PlatformName
                ?? order.Customer?.PlatformUsername
                ?? "-";

            await _mailSettingService.SendOrderReceivedMailAsync(new SendOrderReceivedMailRequest(
                MailSettingId: defaultSetting.Id,
                To: user.Email,
                UserName: $"{user.Name} {user.LastName}",
                OrderNumber: ticimaxOrderNo ?? order.Id.ToString()[..8],
                CustomerName: customerName,
                OrderTotal: $"{orderTotal:N2} {order.CurrencyCode}",
                OrderDate: order.OrderDate.ToString("dd.MM.yyyy"),
                DetailUrl: "#"));
        }
        catch
        {
            // Mail gönderimi başarısız olsa bile sipariş akışı engellenmez
        }
    }

    /// <summary>
    /// Ticimax sipariş servisi client'ı oluşturur.
    /// </summary>
    private static SiparisServisClient CreateClient(string baseUrl)
    {
        const string addressFormat = "https://{0}/Servis/SiparisServis.svc";

        var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            Security =
            {
                Transport = new HttpTransportSecurity
                {
                    ClientCredentialType = HttpClientCredentialType.None
                }
            },
            MaxReceivedMessageSize = 104857600,
            OpenTimeout = TimeSpan.FromMinutes(2),
            CloseTimeout = TimeSpan.FromMinutes(2),
            SendTimeout = TimeSpan.FromMinutes(2),
            ReceiveTimeout = TimeSpan.FromMinutes(2)
        };

        var endpointAddress = new EndpointAddress(new Uri(string.Format(addressFormat, baseUrl)));
        var client = new SiparisServisClient(binding, endpointAddress);

        return client;
    }

    /// <inheritdoc/>
    public async Task<TicimaxGetOrderResult> GetOrderFromTicimaxAsync(
        Guid integrationUserId,
        Guid companyId,
        int? ticimaxOrderId,
        string? ticimaxOrderNo)
    {

        try
        {

        
        if (ticimaxOrderId is null or <= 0 && string.IsNullOrWhiteSpace(ticimaxOrderNo))
            throw AppErrors.TicimaxOrderIdOrNoRequired;

        var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId)
            ?? throw AppErrors.TicimaxConnectionNotFound;

        var filtre = new WebSiparisFiltre
        {
            EntegrasyonAktarildi = -1,
            EntegrasyonParams = new WebSiparisEntegrasyon
            {
                AlanDeger = "",
                Deger = "",
                EntegrasyonKodu = "",
                EntegrasyonParamsAktif = true,
                TabloAlan = "",
                Tanim = ""
            },
            IptalEdilmisUrunler = true,
            FaturaNo = "",
            OdemeDurumu = -1,
            OdemeTipi = -1,
            SiparisDurumu = -1,
            SiparisID = ticimaxOrderId is > 0 ? ticimaxOrderId.Value : 0,
            SiparisKaynagi = "",
            SiparisKodu = "",
            TedarikciID = -1,
            UyeID = -1,
            SiparisNo = ticimaxOrderNo ?? "",
            UyeTelefon = "",
            UrunGetir = true,
            OdemeGetir = true
        };

        var sayfalama = new WebSiparisSayfalama
        {
            BaslangicIndex = 0,
            KayitSayisi = 1,
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };

        using var client = CreateClient(connectionInfo.BaseUrl);
        var siparisler = await client.SelectSiparisAsync(connectionInfo.ClientSecret, filtre, sayfalama);

        if (siparisler is null or { Count: 0 })
            throw AppErrors.TicimaxOrderNotFoundInApi;

        var s = siparisler[0];

        var detail = new TicimaxOrderDetail(
                // Kimlik
                Id: s.ID,
                SiparisNo: s.SiparisNo,
                SiparisKodu: s.SiparisKodu,
                ReferansNo: s.ReferansNo,

                // Durum
                Durum: s.Durum,
                SiparisDurumu: s.SiparisDurumu,

                // Tarihler
                SiparisTarihi: s.SiparisTarihi,
                TeslimatGunu: s.TeslimatGunu,
                TeslimatSaati: s.TeslimatSaati,

                // Müşteri
                AdSoyad: s.AdiSoyadi,
                UyeAdi: s.UyeAdi,
                UyeSoyadi: s.UyeSoyadi,
                Mail: s.Mail,

                // Tutarlar
                ToplamTutar: s.ToplamTutar,
                SiparisToplamTutari: s.SiparisToplamTutari,
                Tutar: s.Tutar,
                ToplamKdv: s.ToplamKdv,
                KargoTutari: s.KargoTutari,
                IndirimTutari: s.IndirimTutari,
                OdenenTutar: s.OdenenTutar,
                Maliyet: s.Maliyet,
                HediyeCekiTutari: s.HediyeCekiTutari,
                HediyePaketiTutari: s.HediyePaketiTutari,
                OzellestirmeTutari: s.OzellestirmeTutari,
                ParaBirimi: s.ParaBirimi,

                // Kargo
                KargoTakipNo: s.KargoTakipNo,
                KargoTakipLink: s.KargoTakipLink,
                KargoTakipNumaralari: s.KargoTakipNumaralari,

                // Adresler
                TeslimatAdresi: s.TeslimatAdresi,
                FaturaAdresi: s.FaturaAdresi,

                // Fatura
                FaturaTarihi: s.FaturaTarihi,
                FaturaUUID: s.FaturaUUID,
                FaturaUrl: s.FaturaUrl,
                EFaturaUrl: s.EFaturaUrl,

                // Ödeme & Pazaryeri
                Odemeler: s.Odemeler,
                OdemeLinki: s.OdemeLinki,
                IsMarketplace: s.IsMarketplace,

                // Ürünler & Kampanyalar
                Urunler: s.Urunler,
                Kampanyalar: s.Kampanyalar,

                // Hediye
                HediyePaketiVar: s.HediyePaketiVar,
                HediyePaketiAliciAdi: s.HediyePaketiAliciAdi,
                HediyePaketiGondericiAdi: s.HediyePaketiGondericiAdi,
                HediyePaketiNotu: s.HediyePaketiNotu,
                HediyeCeki: s.HediyeCeki,

                // Diğer
                SiparisNotu: s.SiparisNotu,
                SiparisKaynagi: s.SiparisKaynagi,
                SiparisDili: s.SiparisDili,
                Kaynak: s.Kaynak);

            return new TicimaxGetOrderResult(true, "Sipariş başarıyla getirildi.", detail);
        }
        catch (Exception ex)
        {
            return new TicimaxGetOrderResult(false, ex.Message, null);
        }
    }

    /// <summary>
    /// Ticimax API üzerinden son 'days' günlük kargo firması bilgisini getirir.
    /// Dönen liste benzersiz KargoFirmaId ve KargoFirmaTanımları içerir.
    /// </summary>
    public async Task<TicimaxGetShipmentsResult> GetCargoInfos(
        Guid integrationUserId,
        Guid companyId,
        int days = 15)
    {
        if (days <= 0)
            days = 15;

        try
        {
            var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId);
            if (connectionInfo is null)
                return new TicimaxGetShipmentsResult(false, "Ticimax bağlantı bilgileri bulunamadı.", null);

            var filtre = new WebSiparisFiltre
            {
                SiparisTarihiBas = DateTime.Now.AddDays(-days),
                SiparisTarihiSon = DateTime.Now,
                EntegrasyonAktarildi = -1,
                EntegrasyonParams = new WebSiparisEntegrasyon
                {
                    AlanDeger = "",
                    Deger = "",
                    EntegrasyonKodu = "",
                    EntegrasyonParamsAktif = true,
                    TabloAlan = "",
                    Tanim = ""
                },
                IptalEdilmisUrunler = true,
                FaturaNo = "",
                OdemeDurumu = -1,
                OdemeTipi = -1,
                SiparisDurumu = -1,
                SiparisID = -1,
                SiparisKaynagi = "",
                SiparisKodu = "",
                TedarikciID = -1,
                UyeID = -1,
                SiparisNo = "",
                UyeTelefon = "",
                UrunGetir = true,
                OdemeGetir = true
            };

            var sayfalama = new WebSiparisSayfalama
            {
                BaslangicIndex = 0,
                KayitSayisi = 1000,
                SiralamaDegeri = "id",
                SiralamaYonu = "Desc"
            };

            using var client = CreateClient(connectionInfo.BaseUrl);
            var siparisler = await client.SelectSiparisAsync(connectionInfo.ClientSecret, filtre, sayfalama);

            if (siparisler is null or { Count: 0 })
                return new TicimaxGetShipmentsResult(true, "Herhangi bir kargo firması bulunamadı.", new List<TicimaxShipmentDto>());

            var shipments = siparisler
                .Where(s => s.KargoFirmaID > 0)
                .Select(s => new TicimaxShipmentDto(s.KargoFirmaID, s.KargoFirmaTanim ?? string.Empty))
                .GroupBy(x => x.KargoFirmaId)
                .Select(g => g.First())
                .ToList();

            return new TicimaxGetShipmentsResult(true, "Kargo firmaları başarıyla getirildi.", shipments);
        }
        catch (Exception ex)
        {
            return new TicimaxGetShipmentsResult(false, ex.Message, null);
        }
    }

    /// <inheritdoc/>
    public async Task<TicimaxCreateGiftCertificateResult> CreateGiftCertificateAsync(
        Guid integrationUserId,
        Guid companyId,
        TicimaxCreateGiftCertificateRequest request)
    {
        try
        {
            var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId);
            if (connectionInfo is null)
                return new TicimaxCreateGiftCertificateResult(false, "Ticimax bağlantı bilgileri bulunamadı.", null, null);

            var hediyeCekiRequest = new WebHediyeCekiOlusturRequest
            {
                Kod = request.Kod ?? string.Empty,
                IndirimDegeri = request.IndirimDegeri,
                IndirimTipi = request.IndirimTipi,
                TarihBaslagic = request.TarihBaslangic,
                TarihBitis = request.TarihBitis,
                KullanimSayisi = request.KullanimSayisi,
                UyeMaksimumKullanimSayisi = request.UyeMaksimumKullanimSayisi,
                UyeID = request.UyeId ?? 0,
                UyeAdi = request.UyeAdi ?? string.Empty,
                GrupAdi = request.GrupAdi ?? string.Empty,
                MinimumUrunTutari = request.MinimumUrunTutari,
                KargoUcretsiz = request.KargoUcretsiz,
                IndirimliUrunleKullanilabilir = request.IndirimliUrunleKullanilabilir,
                BaskaKampanyalarlaBilestirilebilir = request.BaskaKampanyalarlaBilestirilebilir,
                WebAktif = request.WebAktif,
                MobilAktif = request.MobilAktif,
                AndroidAktif = request.AndroidAktif,
                IOSAktif = request.IOSAktif,
                MinTutarKosuldaGecerli = false,
                MinUrunAdedi = 0,
                MaxUrunAdedi = 0,
                KategoriId = 0,
                MarkaID = 0,
                HediyeCekiniOdemeOlarakKaydet = false,
                ParcaliIadeAktif = false,
                ParcaliIptalAktif = false,
                TumuIadeAktif = false,
                TumuIptalAktif = false
            };

            using var client = CreateClient(connectionInfo.BaseUrl);
            var response = await client.HediyeCekiOlusturAsync(connectionInfo.ClientSecret, hediyeCekiRequest);

            if (response.IsError)
                return new TicimaxCreateGiftCertificateResult(false, response.ErrorMessage ?? "Hediye çeki oluşturulamadı.", null, null);

            return new TicimaxCreateGiftCertificateResult(
                Success: true,
                Message: "Hediye çeki başarıyla oluşturuldu.",
                HediyeCekiId: response.HediyeCekiId,
                HediyeCekiKodu: response.HediyeCekiKodu);
        }
        catch (Exception ex)
        {
            return new TicimaxCreateGiftCertificateResult(false, ex.Message, null, null);
        }
    }
}

/// <summary>
/// IntegrationProperties'den alınan Ticimax bağlantı bilgileri (Order servisi için).
/// </summary>
internal record TicimaxOrderConnectionInfo(
    string BaseUrl,
    string ClientSecret);
