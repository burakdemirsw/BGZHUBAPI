using System;

namespace Application.DTOs.Ticimax;

// ══════════════════════════════════════
//  TICIMAX CUSTOMER DTOs
// ══════════════════════════════════════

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
