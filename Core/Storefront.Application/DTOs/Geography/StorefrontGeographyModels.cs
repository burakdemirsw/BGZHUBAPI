namespace Storefront.Application.DTOs.Geography;

/// <summary>İlçe: kodu (AddressDistricts) ve kayıttaki adı.</summary>
public sealed record StorefrontDistrictModel(string Code, string Name);

/// <summary>Mahalle ya da köy; TownName mahalle bir beldedeyse dolu.</summary>
public sealed record StorefrontQuarterModel(string Name, string? TownName, string? PostalCode, bool IsVillage);

/// <summary>
/// Listeyle doğrulanmış adres bölümleri, listedeki yazımla. Quarter: "Caferağa Mah." (mahalle listede yoksa null);
/// PostalCode seçilen mahallenin posta kodu.
/// </summary>
public sealed record StorefrontAddressLocation(string City, string District, string? Quarter, string? PostalCode);
