using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İkas müşteri (listCustomer) sorgu parametreleri. Tüm filtreler opsiyoneldir; hiçbiri verilmezse tüm müşteriler sayfalı listelenir.
/// </summary>
/// <param name="CustomerId">İkas müşteri ID'si (tam eşleşme).</param>
/// <param name="Email">E-posta adresi (tam eşleşme).</param>
/// <param name="Phone">Telefon numarası (tam eşleşme; İkas'ta kayıtlı biçimde, örn. +905xxxxxxxxx).</param>
/// <param name="Phones">Numaranın olası yazımları; verilirse biriyle eşleşen müşteriler döner, <paramref name="Phone"/> kullanılmaz.</param>
/// <param name="Search">Ad, soyad, e-posta ve telefon üzerinde serbest metin arama.</param>
public sealed record IkasCustomerQuery(
    string? CustomerId = null,
    string? Email = null,
    string? Phone = null,
    string? Search = null,
    int Page = 1,
    int Limit = 20,
    IReadOnlyCollection<string>? Phones = null);

/// <summary>
/// İkas müşteri listeleme sonucu (sayfalı).
/// </summary>
public sealed record IkasCustomerPage(
    List<IkasCustomer> Customers,
    bool HasNext,
    int Page,
    int Limit,
    int TotalCount);

public sealed class IkasCustomerResponse
{
    public IkasCustomerResponseData? Data { get; set; }
}

public sealed class IkasCustomerResponseData
{
    public IkasCustomerPagination? ListCustomer { get; set; }
}

public sealed class IkasCustomerPagination
{
    public bool HasNext { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
    public int Count { get; set; }
    public List<IkasCustomer> Data { get; set; } = [];
}

/// <summary>
/// İkas müşteri kaydı. Tarih alanları İkas'ta unix milisaniye olarak döner.
/// </summary>
public sealed class IkasCustomer
{
    public string Id { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Note { get; set; }
    public string? AccountStatus { get; set; }
    public string? SubscriptionStatus { get; set; }
    public double? OrderCount { get; set; }
    public double? TotalOrderPrice { get; set; }
    public bool? IsEmailVerified { get; set; }
    public bool? IsPhoneVerified { get; set; }
    public long? CreatedAt { get; set; }
    public long? UpdatedAt { get; set; }
    public long? FirstOrderDate { get; set; }
    public long? LastOrderDate { get; set; }
    public List<string> TagIds { get; set; } = [];
    public List<string> CustomerGroupIds { get; set; } = [];
    public List<IkasCustomerAddress> Addresses { get; set; } = [];
}

/// <summary>
/// İkas müşteri adresi; sipariş adresinden farklı olarak başlık (title) taşır.
/// </summary>
public sealed class IkasCustomerAddress
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Phone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? PostalCode { get; set; }
    public string? Company { get; set; }
    public string? IdentityNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? TaxOffice { get; set; }
    public bool? IsDefault { get; set; }
    public IkasOrderAddressRef? City { get; set; }
    public IkasOrderAddressRef? District { get; set; }
    public IkasOrderAddressRef? Country { get; set; }
    public IkasOrderAddressRef? State { get; set; }
    public IkasOrderAddressRef? Region { get; set; }
}
