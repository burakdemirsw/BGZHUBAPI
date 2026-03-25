using System;
using System.Threading.Tasks;
using Application.DTOs.Ticimax;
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
