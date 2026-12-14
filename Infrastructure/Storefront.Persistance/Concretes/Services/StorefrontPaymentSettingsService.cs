using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontPaymentSettingsService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontPaymentMethod> methodRepository,
    IStorefrontRepository<StorefrontPaymentMethodMapping> mappingRepository,
    IStorefrontRepository<StorefrontPaymentAccount> accountRepository,
    IStorefrontReferenceRepository referenceRepository,
    StorefrontOrderGatewayResolver gatewayResolver) : IStorefrontPaymentSettingsService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontPaymentMappingResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var widget = await GetWidgetAsync(userId, cancellationToken);
        var methods = await GetActiveMethodsAsync(cancellationToken);
        var mappings = await mappingRepository
            .GetWhere(m => m.CompanyId == widget.CompanyId && m.CompanyExtensionId == widget.CompanyExtensionId, tracking: false)
            .ToDictionaryAsync(m => m.PaymentMethodCode, cancellationToken);
        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
        var account = await GetAccountAsync(widget.CompanyId, methods, cancellationToken);

        return methods.Select(m => ToResponse(m, mappings.GetValueOrDefault(m.Code), gateway, account)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontPaymentMappingResponse>> SaveAsync(Guid userId, SaveStorefrontPaymentMappingsRequest request, CancellationToken cancellationToken = default)
    {
        var widget = await GetWidgetAsync(userId, cancellationToken);
        var methods = await GetActiveMethodsAsync(cancellationToken);
        var methodsByCode = methods.ToDictionary(m => m.Code, StringComparer.Ordinal);
        var mappings = await mappingRepository
            .GetWhere(m => m.CompanyId == widget.CompanyId && m.CompanyExtensionId == widget.CompanyExtensionId)
            .ToDictionaryAsync(m => m.PaymentMethodCode, cancellationToken);
        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
        var account = await GetAccountAsync(widget.CompanyId, methods, cancellationToken);

        var items = request.Items ?? [];
        var now = DateTime.UtcNow;
        foreach (var item in items)
        {
            var code = item.Code?.Trim() ?? string.Empty;
            if (!methodsByCode.TryGetValue(code, out var method))
                throw StorefrontErrors.PaymentMethodUnknown(code);

            var type = ToOptionalCode(item.ExternalPaymentType, method.Description);
            var optionId = ToOptionalCode(item.ExternalPaymentOptionId, method.Description);
            var bankAccountId = ToOptionalCode(item.ExternalBankAccountId, method.Description);

            // Platformun varsayılanı olmayan yöntem, açıksa kod girilmeden sunulamaz.
            if (item.IsEnabled && type is null && gateway.GetDefaultPaymentType(code) is null)
                throw StorefrontErrors.PaymentTypeRequired(method.Description);
            if (item.IsEnabled && StorefrontPaymentRules.RequiresAccount(code) && account is null)
                throw StorefrontErrors.PaymentAccountRequired;

            if (!mappings.TryGetValue(code, out var mapping))
            {
                mapping = new StorefrontPaymentMethodMapping
                {
                    Id = Guid.NewGuid(),
                    CompanyId = widget.CompanyId,
                    CompanyExtensionId = widget.CompanyExtensionId,
                    PaymentMethodCode = code,
                    CreatedUserId = userId,
                    CreatedDate = now,
                };
                await mappingRepository.AddAsync(mapping);
                mappings[code] = mapping;
            }

            mapping.IsEnabled = item.IsEnabled;
            mapping.ExternalPaymentType = type ?? 0; // 0: platformun varsayılanı
            mapping.ExternalPaymentOptionId = optionId;
            mapping.ExternalBankAccountId = bankAccountId;
            if (method.IsCashOnDelivery && item.CashOnDelivery is { } cashOnDelivery)
                StorefrontCashOnDeliveryRules.Apply(mapping, cashOnDelivery, method.Description);
            mapping.LastUpdatedUserId = userId;
            mapping.UpdatedDate = now;
        }

        // Sohbet sipariş alabilmeli: kaydedilecek durumda sunulabilir en az bir yöntem kalır.
        var anyAvailable = methods.Any(m =>
        {
            var mapping = mappings.GetValueOrDefault(m.Code);
            if (!StorefrontPaymentRules.IsEnabled(m.Code, mapping))
                return false;
            // Deneme modundaki hesap sitedeki ziyaretçiye sunulmaz; tek açık yöntem olamaz.
            if (StorefrontPaymentRules.RequiresAccount(m.Code) && account is not { IsTestMode: false })
                return false;
            return mapping is { ExternalPaymentType: > 0 } || gateway.GetDefaultPaymentType(m.Code) is not null;
        });
        if (!anyAvailable)
            throw StorefrontErrors.PaymentMethodRequired;

        await mappingRepository.SaveChangesAsync();
        return methods.Select(m => ToResponse(m, mappings.GetValueOrDefault(m.Code), gateway, account)).ToList();
    }

    /// <summary>Mağazanın PayTR hesabı; hesap isteyen yöntem tanımlı değilse okunmaz.</summary>
    private async Task<StorefrontPaymentAccount?> GetAccountAsync(Guid companyId, List<StorefrontPaymentMethod> methods, CancellationToken cancellationToken)
        => methods.Any(m => StorefrontPaymentRules.RequiresAccount(m.Code))
            ? await accountRepository
                .GetWhere(a => a.CompanyId == companyId && a.ProviderCode == StorefrontCodes.PaymentProviders.PayTr, tracking: false)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

    private async Task<StorefrontWidget> GetWidgetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        return await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetNotFound;
    }

    private Task<List<StorefrontPaymentMethod>> GetActiveMethodsAsync(CancellationToken cancellationToken)
        => methodRepository
            .GetWhere(m => m.IsActive, tracking: false)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(cancellationToken);

    /// <summary>Boş ya da 0 → kullanılmaz (null); negatif değer hatadır.</summary>
    private static int? ToOptionalCode(int? value, string methodName)
    {
        if (value is null or 0)
            return null;
        if (value < 0)
            throw StorefrontErrors.PaymentCodeInvalid(methodName);
        return value;
    }

    private static StorefrontPaymentMappingResponse ToResponse(
        StorefrontPaymentMethod method,
        StorefrontPaymentMethodMapping? mapping,
        IStorefrontOrderGateway gateway,
        StorefrontPaymentAccount? account)
        => new(
            method.Code,
            method.Description,
            method.IsCashOnDelivery,
            StorefrontPaymentRules.IsEnabled(method.Code, mapping),
            mapping is { ExternalPaymentType: > 0 } ? mapping.ExternalPaymentType : null,
            gateway.GetDefaultPaymentType(method.Code),
            mapping?.ExternalPaymentOptionId,
            mapping?.ExternalBankAccountId,
            StorefrontPaymentRules.RequiresAccount(method.Code),
            !StorefrontPaymentRules.RequiresAccount(method.Code) || account is not null,
            method.IsCashOnDelivery
                ? new StorefrontCashOnDeliverySettings(mapping?.MaxOrderAmount, StorefrontCashOnDeliveryRules.ReadTiers(mapping))
                : null);
}
