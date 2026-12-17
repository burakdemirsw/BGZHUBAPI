using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Services.Cargo;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services;

/// <summary>
/// Kargo Eşleme'nin (<c>dbo.OrderSmsCargoMappings</c>) diğer uygulamalara açılan okuması. Kayıt site düzeyindedir; E-Ticaret
/// SMS'in ayarında seçili site değil, istenen site okunur.
/// </summary>
public sealed class OrderSmsSiteCargoMappingReader(
    IOrderSmsRepository<OrderSmsCargoMapping> mappingRepository,
    IOrderSmsReferenceRepository referenceRepository) : ISiteCargoMappingReader
{
    /// <summary>dbo.OrderSmsCargoMappings.ExternalCargoCode uzunluğu; gönderim akışı da kodu bu uzunlukta keser.</summary>
    private const int CodeMaxLength = 50;

    /// <inheritdoc />
    public async Task<SiteCargoMatch?> FindAsync(
        Guid companyId,
        Guid siteCompanyExtensionId,
        string? cargoCode,
        CancellationToken cancellationToken = default)
    {
        var code = cargoCode?.Trim();
        if (string.IsNullOrEmpty(code))
            return null;
        if (code.Length > CodeMaxLength)
            code = code[..CodeMaxLength];

        var cargoId = await mappingRepository
            .GetWhere(m => m.CompanyId == companyId && m.SourceCompanyExtensionId == siteCompanyExtensionId && m.ExternalCargoCode == code,
                tracking: false)
            .Select(m => m.CargoExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        if (cargoId is not { } extensionId)
            return null;

        var cargo = await referenceRepository.GetEnabledCargoAsync(companyId, extensionId, cancellationToken);
        return cargo is null ? null : new SiteCargoMatch(cargo.Id, cargo.Code, cargo.Name);
    }
}
