using System;
using System.Threading.Tasks;
using TicimaxCustomerService;

namespace ExternalServices.Ticimax.Customer;

/// <summary>
/// Ticimax üye (müşteri) işlemleri için servis arayüzü.
/// </summary>
public interface ITicimaxCustomerService
{
    /// <summary>
    /// IntegrationUserId, CompanyId ve CustomerId kullanarak Ticimax'ta müşteri ve adres kaydeder.
    /// IntegrationProperties'den Web_Servis_Kodu ve Alan_Adı değerlerini alır.
    /// Customer ve CustomerAddress tablosundan müşteri bilgilerini alır.
    /// </summary>
    Task<TicimaxSaveCustomerResult> SaveCustomerToTicimaxAsync(Guid integrationUserId, Guid companyId, Guid customerId);

    /// <summary>
    /// Ticimax'ta yeni üye oluşturur, adres bilgilerini kaydeder.
    /// </summary>
    Task<SaveCustomerWithAddressResponse> SaveCustomerAsync(SaveCustomerWithAddressRequest request);

    /// <summary>
    /// Telefon numarasına göre Ticimax'ta üye arar.
    /// </summary>
    Task<Uye?> GetCustomerByPhoneAsync(string phone, string clientSecret, string baseUrl);

    /// <summary>
    /// E-posta adresine göre Ticimax'ta üye arar.
    /// </summary>
    Task<Uye?> GetCustomerByEmailAsync(string email, string clientSecret, string baseUrl);

    /// <summary>
    /// Üye ID'sine göre Ticimax'ta üye arar.
    /// </summary>
    Task<Uye?> GetCustomerByIdAsync(int customerId, string clientSecret, string baseUrl);
}

/// <summary>
/// Ticimax üye ve adres kaydetme isteği.
/// IntegrationUserId, CompanyId, CustomerId ile IntegrationProperties'den bağlantı bilgileri alınır.
/// </summary>
public record SaveCustomerWithAddressRequest
{
    // Zorunlu ID'ler (Application layer'da kullanılacak)
    public Guid IntegrationUserId { get; init; }
    public Guid CompanyId { get; init; }
    public Guid CustomerId { get; init; }

    // Ticimax bağlantı bilgileri (IntegrationProperties'den alınacak)
    public required string BaseUrl { get; init; }
    public required string ClientSecret { get; init; }

    // Müşteri bilgileri
    public required string Email { get; init; }
    public string? Password { get; init; }
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Phone { get; init; }
    public string? CustomerCode { get; init; }

    // Adres bilgileri (opsiyonel)
    public TicimaxAddressInfo? Address { get; init; }
}

/// <summary>
/// Ticimax adres bilgileri.
/// </summary>
public record TicimaxAddressInfo(
    string? Title,
    string? AddressLine,
    string? City,
    string? District,
    string? PostalCode,
    string? Country);

/// <summary>
/// Ticimax üye ve adres kaydetme yanıtı.
/// </summary>
public record SaveCustomerWithAddressResponse(
    int CustomerId,
    int? AddressId,
    bool Success,
    string Message,
    bool AlreadyExists,
    string CreatedUserId = "");

/// <summary>
/// IntegrationProperties'den alınan Ticimax bağlantı bilgileri.
/// </summary>
public record TicimaxConnectionInfo(
    string BaseUrl,
    string ClientSecret);

/// <summary>
/// Ticimax müşteri kaydetme sonucu.
/// </summary>
public record TicimaxSaveCustomerResult(
    int TicimaxCustomerId,
    int? TicimaxAddressId,
    bool Success,
    string Message,
    bool AlreadyExists,
    Guid? CreatedUserId = null);
