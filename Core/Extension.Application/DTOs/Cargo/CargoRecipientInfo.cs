namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Kargo oluşturma isteğindeki alıcı bilgileri.
/// </summary>
public sealed record CargoRecipientInfo
{
    public string FullName { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public string DistrictName { get; init; } = string.Empty;

    /// <summary>MNG il/ilçe kodları; 0 ise MNG adlardan çözümler.</summary>
    public int CityCode { get; init; }
    public int DistrictCode { get; init; }

    public string MobilePhoneNumber { get; init; } = string.Empty;
    public string? HomePhoneNumber { get; init; }
    public string? BusinessPhoneNumber { get; init; }
    public string? Email { get; init; }

    public string? TaxOffice { get; init; }
    public string? TaxNumber { get; init; }

    /// <summary>MNG müşteri numarası (varsa).</summary>
    public string? CustomerId { get; init; }
    public string? RefCustomerId { get; init; }
}
