namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade ekranında seçilebilen kargo şirketi (dbo.WmsReturnCargoCompanies + WmsDeliveryCompanyDesc).
/// </summary>
public sealed record WmsCargoCompanyResponse(
    string Code,
    string Name,
    string? LogoUrl,
    string? CustomerNo,
    string? AccountTitle);
