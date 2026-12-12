using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public partial class StorefrontWidgetService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontCatalogService catalogService,
    IAiChatContextService aiContext) : IStorefrontWidgetService
{
    private const int MaxTitleLength = 100;
    private const int MaxWelcomeMessageLength = 500;
    private const int MaxBankTransferInfoLength = 1000;
    private const int MaxAllowedDomainsLength = 1000;

    /// <summary>Widget'ın bağlanabileceği sağlayıcılar; yeni platform eklendikçe genişler.</summary>
    private static readonly string[] SupportedProviderCodes = [StorefrontCodes.SourceProviders.Ticimax];

    /// <inheritdoc />
    public async Task<StorefrontWidgetPageResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, SupportedProviderCodes, cancellationToken);
        var aiProviders = await GetAiProvidersAsync(cancellationToken);
        var catalog = widget is null ? null : await catalogService.GetStatusAsync(userId, cancellationToken);

        return new StorefrontWidgetPageResponse(widget is null ? null : ToResponse(widget), sources, aiProviders, catalog);
    }

    /// <summary>Aktif AI sağlayıcıları ve aktif modelleri.</summary>
    private async Task<List<StorefrontAiProviderOptionResponse>> GetAiProvidersAsync(CancellationToken cancellationToken)
    {
        var providers = await aiContext.GetActiveProvidersAsync(cancellationToken);
        var result = new List<StorefrontAiProviderOptionResponse>();
        foreach (var provider in providers)
        {
            var models = await aiContext.GetModelsAsync(provider.Id, cancellationToken);
            result.Add(new StorefrontAiProviderOptionResponse(
                provider.Id,
                provider.Name,
                models.Select(m => new StorefrontAiModelOptionResponse(m.Id, m.ModelCode)).ToList()));
        }

        return result;
    }

    /// <summary>Seçilen sağlayıcı aktif olmalı; model seçildiyse o sağlayıcının aktif modeli olmalı.</summary>
    private async Task ValidateAiModelAsync(Guid? providerId, Guid? modelId, CancellationToken cancellationToken)
    {
        if (providerId is null)
        {
            if (modelId is not null)
                throw StorefrontErrors.WidgetAiModelInvalid;
            return;
        }

        var providers = await aiContext.GetActiveProvidersAsync(cancellationToken);
        if (providers.All(p => p.Id != providerId))
            throw StorefrontErrors.WidgetAiModelInvalid;

        if (modelId is not null)
        {
            var models = await aiContext.GetModelsAsync(providerId.Value, cancellationToken);
            if (models.All(m => m.Id != modelId))
                throw StorefrontErrors.WidgetAiModelInvalid;
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontWidgetResponse> SaveAsync(Guid userId, SaveStorefrontWidgetRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var domains = NormalizeDomains(request.AllowedDomains);
        var title = request.Title?.Trim() ?? string.Empty;
        var position = request.Position?.Trim().ToLowerInvariant() ?? string.Empty;
        var accentColor = string.IsNullOrWhiteSpace(request.AccentColor) ? null : request.AccentColor.Trim();

        if (title.Length == 0)
            throw StorefrontErrors.WidgetTitleRequired;
        if (position is not (StorefrontCodes.WidgetPositions.Right or StorefrontCodes.WidgetPositions.Left))
            throw StorefrontErrors.WidgetPositionInvalid;
        if (accentColor is not null && !HexColorRegex().IsMatch(accentColor))
            throw StorefrontErrors.WidgetColorInvalid;

        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, SupportedProviderCodes, cancellationToken);
        if (!sources.Any(s => s.CompanyExtensionId == request.CompanyExtensionId && s.IsEnabled))
            throw StorefrontErrors.SourceExtensionInvalid;

        var aiProviderId = request.AiProviderId is { } requestedProvider && requestedProvider != Guid.Empty ? requestedProvider : (Guid?)null;
        var aiModelId = request.AiModelId is { } requestedModel && requestedModel != Guid.Empty ? requestedModel : (Guid?)null;
        await ValidateAiModelAsync(aiProviderId, aiModelId, cancellationToken);

        var now = DateTime.UtcNow;
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken);

        if (widget is null)
        {
            widget = new StorefrontWidget
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                PublicKey = StorefrontTokens.NewPublicKey(),
                CreatedUserId = userId,
                CreatedDate = now,
            };
            await widgetRepository.AddAsync(widget);
        }

        widget.CompanyExtensionId = request.CompanyExtensionId;
        widget.AllowedDomains = string.Join(',', domains);
        widget.Position = position;
        widget.Title = Truncate(title, MaxTitleLength)!;
        widget.WelcomeMessage = Truncate(request.WelcomeMessage?.Trim(), MaxWelcomeMessageLength);
        widget.AccentColor = accentColor;
        widget.IsPhoneVerificationEnabled = request.IsPhoneVerificationEnabled;
        widget.BankTransferInfo = Truncate(request.BankTransferInfo?.Trim(), MaxBankTransferInfoLength);
        widget.ShippingCompanyExternalId = request.ShippingCompanyExternalId is > 0 ? request.ShippingCompanyExternalId : null;
        widget.AiProviderId = aiProviderId;
        widget.AiModelId = aiModelId;
        widget.IsActive = request.IsActive;
        widget.LastUpdatedUserId = userId;
        widget.UpdatedDate = now;

        await widgetRepository.SaveChangesAsync();
        return ToResponse(widget);
    }

    /// <inheritdoc />
    public async Task<StorefrontWidgetResponse> RegenerateKeyAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetNotFound;

        widget.PublicKey = StorefrontTokens.NewPublicKey();
        widget.LastUpdatedUserId = userId;
        widget.UpdatedDate = DateTime.UtcNow;

        await widgetRepository.SaveChangesAsync();
        return ToResponse(widget);
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    /// <summary>Alan adlarını okunur biçime çevirir, tekrarları atar; en az bir geçerli alan adı ister.</summary>
    private static List<string> NormalizeDomains(IReadOnlyList<string>? values)
    {
        var domains = new List<string>();
        foreach (var value in values ?? [])
        {
            if (string.IsNullOrWhiteSpace(value))
                continue;

            var domain = StorefrontDomainRules.NormalizeDomain(value)
                ?? throw StorefrontErrors.WidgetDomainInvalid(value.Trim());
            if (!domains.Contains(domain))
                domains.Add(domain);
        }

        if (domains.Count == 0)
            throw StorefrontErrors.WidgetDomainRequired;
        if (string.Join(',', domains).Length > MaxAllowedDomainsLength)
            throw StorefrontErrors.WidgetDomainInvalid(domains[^1]);

        return domains;
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? null : value.Length <= maxLength ? value : value[..maxLength];

    private static StorefrontWidgetResponse ToResponse(StorefrontWidget w) => new(
        w.Id,
        w.CompanyExtensionId,
        w.PublicKey,
        StorefrontDomainRules.Split(w.AllowedDomains),
        w.Position,
        w.Title,
        w.WelcomeMessage,
        w.AccentColor,
        w.IsPhoneVerificationEnabled,
        w.BankTransferInfo,
        w.ShippingCompanyExternalId,
        w.AiProviderId,
        w.AiModelId,
        w.IsActive,
        w.CreatedDate,
        w.UpdatedDate);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();
}
