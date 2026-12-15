using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade ekranında seçilebilen kargo şirketi (dbo.WmsReturnClaimCargoCompanies); kod ve ad kargo firmasının
/// extension tanımından (dbo.ExtensionDefinitions) okunur.
/// </summary>
public sealed record WmsCargoCompanyResponse(
    Guid CargoExtensionId,
    string Code,
    string Name,
    string? CustomerNo,
    string? AccountTitle);
