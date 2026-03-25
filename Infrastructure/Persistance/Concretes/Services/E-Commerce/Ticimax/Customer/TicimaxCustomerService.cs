using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Application.DTOs.Ticimax;
using Application.Repositories;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using TicimaxCustomerService;
using CustomerEntity = Domain.Entities.Customer;

namespace ExternalServices.Ticimax.Customer;

/// <summary>
/// Ticimax üye (müþteri) iþlemleri servisi.
/// </summary>
public class TicimaxCustomerService : ITicimaxCustomerService
{
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerAddressRepository _customerAddressRepository;
    private readonly IIntegrationCustomerRepository _integrationCustomerRepository;

    private const string KeyWebServisKodu = "Web_Servis_Kodu";
    private const string KeyAlanAdi = "Alan_Adý";

    public TicimaxCustomerService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        ICustomerRepository customerRepository,
        ICustomerAddressRepository customerAddressRepository,
        IIntegrationCustomerRepository integrationCustomerRepository)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _customerRepository = customerRepository;
        _customerAddressRepository = customerAddressRepository;
        _integrationCustomerRepository = integrationCustomerRepository;
    }

    /// <summary>
    /// IntegrationUserId, CompanyId ve CustomerId kullanarak Ticimax'ta müþteri ve adres kaydeder.
    /// </summary>
    public async Task<TicimaxSaveCustomerResult> SaveCustomerToTicimaxAsync(
        Guid integrationUserId,
        Guid companyId,
        Guid customerId)
    {
        try
        {
            // Mevcut entegrasyon kontrolü - en baþta yap
            var existingIntegration = await CheckExistingIntegrationAsync(companyId, integrationUserId, customerId);
            if (existingIntegration is not null)
                return new TicimaxSaveCustomerResult(
                    TicimaxCustomerId: -1,
                    TicimaxAddressId: null,
                    Success: false,
                    Message: "Bu müþteri zaten entegrasyona kayýtlý",
                    AlreadyExists: true);

            var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId);
            if (connectionInfo is null)
                return CreateFailedResult("Ticimax baðlantý bilgileri bulunamadý (Web_Servis_Kodu veya Alan_Adý eksik)");

            var customer = await GetCustomerWithDetailsAsync(customerId);
            if (customer is null)
                return CreateFailedResult("Müþteri bulunamadý");

            var (phone, email) = ExtractContactInfo(customer);
            var (firstName, lastName) = ExtractNameInfo(customer);
            var addressInfo = await GetCustomerAddressInfoAsync(customerId);

            var request = BuildSaveRequest(
                integrationUserId, companyId, customerId,
                connectionInfo, email, firstName, lastName, phone, addressInfo);

            var response = await SaveCustomerAsync(request);

            return new TicimaxSaveCustomerResult(
                TicimaxCustomerId: response.CustomerId,
                TicimaxAddressId: response.AddressId,
                Success: response.Success,
                Message: response.Message,
                AlreadyExists: response.AlreadyExists);
        }
        catch (Exception ex)
        {
            return CreateFailedResult(ex.Message);
        }
    }

    /// <summary>
    /// IntegrationCustomers'da mevcut kayýt kontrolü yapar.
    /// </summary>
    private async Task<IntegrationCustomer?> CheckExistingIntegrationAsync(Guid companyId, Guid integrationUserId, Guid customerId)
    {
        return await _integrationCustomerRepository
            .GetWhere(ic => ic.CompanyId == companyId
                && ic.IntegrationUserId == integrationUserId
                && ic.CustomerId == customerId, tracking: false)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Baþarýsýz sonuç oluþturur.
    /// </summary>
    private static TicimaxSaveCustomerResult CreateFailedResult(string message)
    {
        return new TicimaxSaveCustomerResult(
            TicimaxCustomerId: -1,
            TicimaxAddressId: null,
            Success: false,
            Message: message,
            AlreadyExists: false);
    }

    /// <summary>
    /// Customer bilgilerini Contacts ve Descriptions ile birlikte alýr.
    /// </summary>
    private async Task<CustomerEntity?> GetCustomerWithDetailsAsync(Guid customerId)
    {
        return await _customerRepository
            .GetWhere(c => c.Id == customerId, tracking: false)
            .Include(c => c.Contacts.Where(contact => !contact.IsBlocked))
            .Include(c => c.Descriptions)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Müþteri iletiþim bilgilerinden telefon ve e-posta çýkarýr.
    /// </summary>
    private static (string Phone, string Email) ExtractContactInfo(CustomerEntity customer)
    {
        var contacts = customer.Contacts;

        var phoneContact = contacts.FirstOrDefault(c =>
            c.Value.StartsWith("5") || c.Value.StartsWith("+90") || c.Value.StartsWith("05"));
        var emailContact = contacts.FirstOrDefault(c => c.Value.Contains('@'));

        var phone = phoneContact?.Value ?? string.Empty;
        var email = emailContact?.Value ?? $"{customer.PlatformAccountId}@temp.com";

        return (phone, email);
    }

    /// <summary>
    /// Müþteri bilgilerinden isim ve soyisim çýkarýr.
    /// </summary>
    private static (string FirstName, string LastName) ExtractNameInfo(CustomerEntity customer)
    {
        var customerDescription = customer.Descriptions.FirstOrDefault();

        if (customerDescription is not null && !string.IsNullOrWhiteSpace(customerDescription.FirstName))
        {
            var nameParts = customerDescription.FirstName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return (nameParts[0], customerDescription.LastName ?? string.Empty);
        }

        var fallbackParts = customer.PlatformUsername?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var firstName = fallbackParts.Length > 0 ? fallbackParts[0] : customer.PlatformUsername ?? "Müþteri";
        var lastName = fallbackParts.Length > 1 ? string.Join(" ", fallbackParts.Skip(1)) : string.Empty;

        return (firstName, lastName);
    }

    /// <summary>
    /// Müþteri adres bilgilerini alýr.
    /// </summary>
    private async Task<TicimaxAddressInfo?> GetCustomerAddressInfoAsync(Guid customerId)
    {
        var customerAddress = await _customerAddressRepository
            .GetWhere(a => a.CustomerId == customerId && !a.IsBlocked, tracking: false)
            .Include(a => a.City)
            .Include(a => a.District)
            .Include(a => a.Country)
            .FirstOrDefaultAsync();

        if (customerAddress is null)
            return null;

        return new TicimaxAddressInfo(
            Title: "Varsayýlan Adres",
            AddressLine: customerAddress.AddressLine,
            City: customerAddress.City?.Name,
            District: customerAddress.District?.Name,
            PostalCode: customerAddress.PostalCode,
            Country: customerAddress.Country?.Name ?? "Türkiye");
    }

    /// <summary>
    /// Ticimax kaydetme isteði oluþturur.
    /// </summary>
    private static SaveCustomerWithAddressRequest BuildSaveRequest(
        Guid integrationUserId,
        Guid companyId,
        Guid customerId,
        TicimaxConnectionInfo connectionInfo,
        string email,
        string firstName,
        string lastName,
        string phone,
        TicimaxAddressInfo? addressInfo)
    {
        return new SaveCustomerWithAddressRequest
        {
            IntegrationUserId = integrationUserId,
            CompanyId = companyId,
            CustomerId = customerId,
            BaseUrl = connectionInfo.BaseUrl,
            ClientSecret = connectionInfo.ClientSecret,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            Phone = phone,
            CustomerCode = customerId.ToString(),
            Address = addressInfo
        };
    }

    /// <summary>
    /// IntegrationProperties'den Ticimax baðlantý bilgilerini alýr.
    /// </summary>
    private async Task<TicimaxConnectionInfo?> GetConnectionInfoAsync(Guid companyId, Guid integrationUserId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.CompanyId == companyId
                && p.IntegrationUserId == integrationUserId
                && !p.IsBlocked, tracking: false)
            .ToListAsync();

        var clientSecret = properties.FirstOrDefault(p => p.Key == KeyWebServisKodu)?.Value;
        var baseUrl = properties.FirstOrDefault(p => p.Key == KeyAlanAdi)?.Value;

        if (string.IsNullOrWhiteSpace(clientSecret) || string.IsNullOrWhiteSpace(baseUrl))
            return null;

        return new TicimaxConnectionInfo(baseUrl, clientSecret);
    }

    /// <summary>
    /// Ticimax'ta yeni üye oluþturur, adres bilgilerini kaydeder.
    /// </summary>
    public async Task<SaveCustomerWithAddressResponse> SaveCustomerAsync(SaveCustomerWithAddressRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            using var client = CreateClient(request.BaseUrl);

            var (ticimaxCustomerId, alreadyExists, errorResponse) = await GetOrCreateTicimaxCustomerAsync(client, request);
            if (errorResponse is not null)
                return errorResponse;

            var (addressId, addressErrorResponse) = await SaveTicimaxAddressAsync(client, request, ticimaxCustomerId);
            if (addressErrorResponse is not null)
                return addressErrorResponse;

            await SaveIntegrationCustomerAsync(request, ticimaxCustomerId, addressId);

            return CreateSuccessResponse(ticimaxCustomerId, addressId, alreadyExists);
        }
        catch (Exception ex)
        {
            return CreateFailedSaveResponse(ex.Message);
        }
    }

    /// <summary>
    /// Ticimax'ta müþteri alýr veya oluþturur.
    /// </summary>
    private async Task<(int CustomerId, bool AlreadyExists, SaveCustomerWithAddressResponse? ErrorResponse)> GetOrCreateTicimaxCustomerAsync(
        UyeServisClient client,
        SaveCustomerWithAddressRequest request)
    {
        // Telefon ile mevcut üye kontrolü
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            var existingCustomer = await GetCustomerByPhoneInternalAsync(client, request.Phone, request.ClientSecret);
            if (existingCustomer is not null)
                return (existingCustomer.ID, true, null);
        }

        // Yeni üye oluþtur
        var ticimaxCustomerId = await CreateTicimaxCustomerAsync(client, request);

        if (ticimaxCustomerId <= 0)
        {
            var errorResponse = new SaveCustomerWithAddressResponse(
                CustomerId: ticimaxCustomerId,
                AddressId: null,
                Success: false,
                Message: "Ticimax'ta üye oluþturulamadý",
                AlreadyExists: false);
            return (ticimaxCustomerId, false, errorResponse);
        }

        return (ticimaxCustomerId, false, null);
    }

    /// <summary>
    /// Ticimax'ta yeni müþteri oluþturur.
    /// </summary>
    private async Task<int> CreateTicimaxCustomerAsync(UyeServisClient client, SaveCustomerWithAddressRequest request)
    {
        var normalizedPhone = NormalizePhoneNumber(request.Phone);

        var uye = new Uye
        {
            ID = 0,
            Mail = request.Email,
            Sifre = request.Password ?? GenerateRandomPassword(),
            Isim = request.FirstName ?? string.Empty,
            Soyisim = request.LastName ?? string.Empty,
            Telefon = normalizedPhone,
            CepTelefonu = normalizedPhone,
        };

        var ayar = new UyeAyar
        {
            MailGuncelle = true,
            SifreGuncelle = true,
            IsimGuncelle = true,
            TelefonGuncelle = !string.IsNullOrWhiteSpace(request.Phone),
            CepTelefonuGuncelle = !string.IsNullOrWhiteSpace(request.Phone),
            MailIzinGuncelle = true,
            SmsIzinGuncelle = true,
            MusteriKoduGuncelle = true,
        };

        return await client.SaveUyeAsync(request.ClientSecret, uye, ayar);
    }

    /// <summary>
    /// Ticimax'ta adres kaydeder.
    /// </summary>
    private async Task<(int? AddressId, SaveCustomerWithAddressResponse? ErrorResponse)> SaveTicimaxAddressAsync(
        UyeServisClient client,
        SaveCustomerWithAddressRequest request,
        int ticimaxCustomerId)
    {
        if (request.Address is null)
            return (null, null);

        var uyeAdres = new UyeAdres
        {
            UyeId = ticimaxCustomerId,
            Tanim = request.Address.Title ?? "Varsayýlan Adres",
            AliciAdi = $"{request.FirstName} {request.LastName}".Trim(),
            AliciTelefon = NormalizePhoneNumber(request.Phone),
            Sehir = request.Address.City ?? string.Empty,
            Ilce = request.Address.District ?? string.Empty,
            Adres = request.Address.AddressLine ?? string.Empty,
            PostaKodu = request.Address.PostalCode ?? string.Empty,
            Ulke = request.Address.Country ?? "Türkiye",
            Aktif = true,
            IsKurumsal = false,
        };

        var addressId = await client.SaveUyeAdresAsync(request.ClientSecret, uyeAdres);

        if (addressId <= 0)
        {
            var errorResponse = new SaveCustomerWithAddressResponse(
                CustomerId: ticimaxCustomerId,
                AddressId: null,
                Success: false,
                Message: "Ticimax'ta adres oluþturulamadý",
                AlreadyExists: false);
            return (null, errorResponse);
        }

        return (addressId, null);
    }

    /// <summary>
    /// IntegrationCustomers tablosuna kayýt ekler.
    /// </summary>
    private async Task SaveIntegrationCustomerAsync(SaveCustomerWithAddressRequest request, int ticimaxCustomerId, int? addressId)
    {
        var integrationCustomer = new IntegrationCustomer
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            IntegrationUserId = request.IntegrationUserId,
            CustomerId = request.CustomerId,
            CreatedUserId = ticimaxCustomerId.ToString(),
            CreatedAddressId = addressId?.ToString() ?? string.Empty,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _integrationCustomerRepository.AddAsync(integrationCustomer);
        await _integrationCustomerRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Baþarýlý kaydetme yanýtý oluþturur.
    /// </summary>
    private static SaveCustomerWithAddressResponse CreateSuccessResponse(int customerId, int? addressId, bool alreadyExists)
    {
        return new SaveCustomerWithAddressResponse(
            CustomerId: customerId,
            AddressId: addressId,
            Success: true,
            Message: alreadyExists ? "Üye zaten mevcut, adres güncellendi" : "Üye ve adres baþarýyla kaydedildi",
            AlreadyExists: alreadyExists);
    }

    /// <summary>
    /// Baþarýsýz kaydetme yanýtý oluþturur.
    /// </summary>
    private static SaveCustomerWithAddressResponse CreateFailedSaveResponse(string message)
    {
        return new SaveCustomerWithAddressResponse(
            CustomerId: -1,
            AddressId: null,
            Success: false,
            Message: message,
            AlreadyExists: false);
    }

    /// <summary>
    /// Telefon numarasýna göre Ticimax'ta üye arar.
    /// </summary>
    public async Task<Uye?> GetCustomerByPhoneAsync(string phone, string clientSecret, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);

        using var client = CreateClient(baseUrl);
        return await GetCustomerByPhoneInternalAsync(client, phone, clientSecret);
    }

    /// <summary>
    /// E-posta adresine göre Ticimax'ta üye arar.
    /// </summary>
    public async Task<Uye?> GetCustomerByEmailAsync(string email, string clientSecret, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);

        using var client = CreateClient(baseUrl);

        var filtre = new UyeFiltre
        {
            Mail = email,
            Aktif = 1,
        };

        var sayfalama = new UyeSayfalama
        {
            SayfaNo = 1,
            KayitSayisi = 1,
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };

        var uyeler = await client.SelectUyelerAsync(clientSecret, filtre, sayfalama);
        return uyeler is { Count: > 0 } ? uyeler[0] : null;
    }

    /// <summary>
    /// Üye ID'sine göre Ticimax'ta üye arar.
    /// </summary>
    public async Task<Uye?> GetCustomerByIdAsync(int customerId, string clientSecret, string baseUrl)
    {
        if (customerId <= 0)
            return null;

        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);

        using var client = CreateClient(baseUrl);

        var filtre = new UyeFiltre
        {
            UyeID = customerId,
            Aktif = 1,
        };

        var sayfalama = new UyeSayfalama
        {
            SayfaNo = 1,
            KayitSayisi = 1,
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };

        var uyeler = await client.SelectUyelerAsync(clientSecret, filtre, sayfalama);
        return uyeler is { Count: > 0 } ? uyeler[0] : null;
    }

    private static async Task<Uye?> GetCustomerByPhoneInternalAsync(UyeServisClient client, string phone, string clientSecret)
    {
        var filtre = new UyeFiltre
        {
            Telefon = phone,
            Aktif = 1,
        };

        var sayfalama = new UyeSayfalama
        {
            SayfaNo = 1,
            KayitSayisi = 1,
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };

        var uyeler = await client.SelectUyelerAsync(clientSecret, filtre, sayfalama);
        return uyeler is { Count: > 0 } ? uyeler[0] : null;
    }

    private static UyeServisClient CreateClient(string baseUrl)
    {
        const string addressFormat = "https://{0}/Servis/UyeServis.svc";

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
        var client = new UyeServisClient(binding, endpointAddress);

        return client;
    }

    private static string GenerateRandomPassword()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    /// <summary>
    /// Telefon numarasýný 05 ile baþlayacak þekilde normalize eder.
    /// </summary>
    private static string NormalizePhoneNumber(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return string.Empty;

        // Sadece rakamlarý al
        var digits = new string(phone.Where(char.IsDigit).ToArray());

        if (string.IsNullOrEmpty(digits))
            return string.Empty;

        // +90 veya 90 ile baþlýyorsa kaldýr
        if (digits.StartsWith("90") && digits.Length > 10)
            digits = digits[2..];

        // 5 ile baþlýyorsa baþýna 0 ekle
        if (digits.StartsWith('5') && digits.Length == 10)
            digits = "0" + digits;

        // 05 ile baþlamýyorsa veya 11 haneli deðilse orijinali döndür
        if (!digits.StartsWith("05") || digits.Length != 11)
            return phone;

        return digits;
    }
}

