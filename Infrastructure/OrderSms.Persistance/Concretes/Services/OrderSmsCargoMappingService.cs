using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsCargoMappingService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsCargoMapping> mappingRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository,
    ILogger<OrderSmsCargoMappingService> logger) : IOrderSmsCargoMappingService
{
    // dbo.OrderSmsCargoMappings sütun uzunlukları; gönderim akışı da sitedeki kodu aynı uzunlukta keser.
    private const int CodeMaxLength = 50;
    private const int NameMaxLength = 150;
    private const int UrlMaxLength = 500;

    /// <inheritdoc />
    public async Task<OrderSmsCargoMappingsResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var cargoOptions = await referenceRepository.GetCargoOptionsAsync(companyId, cancellationToken);
        var sourceId = await GetSourceIdAsync(companyId, cancellationToken);
        if (sourceId is null)
            return new OrderSmsCargoMappingsResponse(null, null, [], cargoOptions);

        var source = await referenceRepository.GetCompanyExtensionAsync(sourceId.Value, cancellationToken);
        var mappings = await mappingRepository
            .GetWhere(m => m.CompanyId == companyId && m.SourceCompanyExtensionId == sourceId.Value, tracking: false)
            .ToListAsync(cancellationToken);

        var cargoNames = await GetCargoNamesAsync(mappings, cancellationToken);
        var nameComparer = StringComparer.Create(OrderSmsProviderCode.TurkishCulture, ignoreCase: true);

        // Eşlenmemiş satırlar önce: ekranın asıl işi onları eşlemek.
        var items = mappings
            .OrderBy(m => m.CargoExtensionId.HasValue)
            .ThenBy(m => m.ExternalCargoName, nameComparer)
            .Select(m => ToResponse(m, cargoNames))
            .ToList();

        return new OrderSmsCargoMappingsResponse(sourceId, source?.Name, items, cargoOptions);
    }

    /// <inheritdoc />
    public async Task<OrderSmsCargoMappingResponse> SaveAsync(Guid userId, SaveOrderSmsCargoMappingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        if (request.CargoExtensionId is { } cargoId)
        {
            var cargoOptions = await referenceRepository.GetCargoOptionsAsync(companyId, cancellationToken);
            if (cargoOptions.All(c => c.ExtensionId != cargoId))
                throw OrderSmsErrors.CargoExtensionInvalid;
        }

        var trackingUrl = NormalizeTrackingUrl(request.TrackingUrlTemplate);
        var now = DateTime.UtcNow;
        OrderSmsCargoMapping mapping;

        if (request.Id is { } id)
        {
            mapping = await mappingRepository
                .GetWhere(m => m.Id == id && m.CompanyId == companyId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw OrderSmsErrors.CargoMappingNotFound;
        }
        else
        {
            var sourceId = await GetSourceIdAsync(companyId, cancellationToken) ?? throw OrderSmsErrors.SettingsNotFound;
            var code = Truncate(request.ExternalCargoCode, CodeMaxLength);
            var name = Truncate(request.ExternalCargoName, NameMaxLength);
            if (code is null || name is null)
                throw OrderSmsErrors.CargoCodeRequired;

            var exists = await mappingRepository
                .GetWhere(m => m.SourceCompanyExtensionId == sourceId && m.ExternalCargoCode == code, tracking: false)
                .AnyAsync(cancellationToken);
            if (exists)
                throw OrderSmsErrors.CargoCodeDuplicate(code);

            mapping = new OrderSmsCargoMapping
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                SourceCompanyExtensionId = sourceId,
                ExternalCargoCode = code,
                ExternalCargoName = name,
                IsAutoCreated = false,
                CreatedDate = now,
            };
            await mappingRepository.AddAsync(mapping);
        }

        mapping.CargoExtensionId = request.CargoExtensionId;
        mapping.TrackingUrlTemplate = trackingUrl;
        mapping.LastUpdatedUserId = userId;
        mapping.UpdatedDate = now;

        try
        {
            await mappingRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (request.Id is null)
        {
            // Gönderim akışı aynı kodu bu arada kendiliğinden açtıysa benzersiz indeks yakalar.
            logger.LogDebug(ex, "E-Ticaret SMS: kargo eşlemesi eklenemedi. Code={Code}", mapping.ExternalCargoCode);
            throw OrderSmsErrors.CargoCodeDuplicate(mapping.ExternalCargoCode);
        }

        var cargoNames = await GetCargoNamesAsync([mapping], cancellationToken);
        return ToResponse(mapping, cargoNames);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var mapping = await mappingRepository
            .GetWhere(m => m.Id == id && m.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw OrderSmsErrors.CargoMappingNotFound;

        mappingRepository.Remove(mapping);
        await mappingRepository.SaveChangesAsync();
    }

    private Task<Guid?> GetSourceIdAsync(Guid companyId, CancellationToken cancellationToken)
        => settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SourceCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);

    private Task<Dictionary<Guid, string>> GetCargoNamesAsync(IEnumerable<OrderSmsCargoMapping> mappings, CancellationToken cancellationToken)
        => referenceRepository.GetExtensionNamesAsync(
            mappings.Where(m => m.CargoExtensionId.HasValue).Select(m => m.CargoExtensionId!.Value).Distinct().ToList(),
            cancellationToken);

    /// <summary>
    /// Boşsa null. Dolu şablon http(s) adresi olmalı ve {TrackingNumber} içermelidir (SMS'te takip numarasıyla doldurulur).
    /// </summary>
    private static string? NormalizeTrackingUrl(string? value)
    {
        var url = value?.Trim();
        if (string.IsNullOrEmpty(url))
            return null;

        var sample = url.Replace(OrderSmsCodes.Placeholders.TrackingNumber, "1234567890", StringComparison.Ordinal);
        var isValid = url.Length <= UrlMaxLength
                      && url.Contains(OrderSmsCodes.Placeholders.TrackingNumber, StringComparison.Ordinal)
                      && Uri.TryCreate(sample, UriKind.Absolute, out var uri)
                      && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        return isValid ? url : throw OrderSmsErrors.TrackingUrlInvalid;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static OrderSmsCargoMappingResponse ToResponse(OrderSmsCargoMapping mapping, IReadOnlyDictionary<Guid, string> cargoNames) => new(
        mapping.Id,
        mapping.ExternalCargoCode,
        mapping.ExternalCargoName,
        mapping.CargoExtensionId,
        mapping.CargoExtensionId is { } cargoId ? cargoNames.GetValueOrDefault(cargoId) : null,
        mapping.TrackingUrlTemplate,
        mapping.IsAutoCreated,
        mapping.LastSeenDate);
}
