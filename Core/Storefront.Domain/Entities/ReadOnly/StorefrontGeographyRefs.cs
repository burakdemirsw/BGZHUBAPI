namespace Storefront.Domain.Entities.ReadOnly;

/// <summary>dbo.AddressDistricts — adres formunun ilçe listesi için okunur (bütün şirketler için ortak).</summary>
public class StorefrontDistrictRef
{
    public string DistrictCode { get; set; } = string.Empty;
    public string CityCode { get; set; } = string.Empty;
    public string DistrictName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

/// <summary>dbo.AddressQuarters — adres formunun mahalle / köy listesi için okunur.</summary>
public class StorefrontQuarterRef
{
    public string QuarterCode { get; set; } = string.Empty;
    public string DistrictCode { get; set; } = string.Empty;
    public string QuarterName { get; set; } = string.Empty;
    /// <summary>Mahalle bir beldedeyse beldenin adı.</summary>
    public string? TownName { get; set; }
    public string? PostalCode { get; set; }
    public bool IsVillage { get; set; }
    public bool IsActive { get; set; }
}
