using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.Constants;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services;

/// <summary>
/// IntegrationUser için zorunlu IntegrationProperty alanlarının doğrulamasını yapar.
/// </summary>
public class IntegrationPropertyValidationService : IIntegrationPropertyValidationService
{
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;

    private static readonly IntegrationConstants.IntegrationPropertyKey[] RequiredKeys =
    [
        IntegrationConstants.IntegrationPropertyKey.XmlUrl,
        IntegrationConstants.IntegrationPropertyKey.WebServisKodu,
        IntegrationConstants.IntegrationPropertyKey.AlanAdi,
        IntegrationConstants.IntegrationPropertyKey.KargoFirmaId
    ];

    public IntegrationPropertyValidationService(IIntegrationPropertyRepository integrationPropertyRepository)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
    }

    /// <inheritdoc/>
    public async Task<IntegrationPropertyValidationResult> ValidateRequiredPropertiesAsync(Guid integrationUserId, Guid companyId)
    {
        var requiredKeyStrings = RequiredKeys
            .Select(k => k.ToKey())
            .ToList();

        var properties = await _integrationPropertyRepository
            .GetWhere(
                p => p.IntegrationUserId == integrationUserId
                     && p.CompanyId == companyId
                     && !p.IsBlocked
                     && requiredKeyStrings.Contains(p.Key),
                tracking: false)
            .ToListAsync();

        var missingKeys = new List<string>();

        foreach (var key in RequiredKeys)
        {
            var keyString = key.ToKey();
            var prop = properties.FirstOrDefault(p => p.Key == keyString);

            if (prop is null || string.IsNullOrWhiteSpace(prop.Value))
            {
                missingKeys.Add(keyString);
            }
        }

        if (missingKeys.Count > 0)
        {
            var message = $"Eksik veya boş entegrasyon alanları: {string.Join(", ", missingKeys)}";
            return new IntegrationPropertyValidationResult(false, message);
        }

        return new IntegrationPropertyValidationResult(true, null);
    }
}
