using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.ConnectionTest;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Entities.ReadOnly;
using OrderSms.Persistance.Concretes.Services.Common;
using OrderSms.Persistance.Context;

namespace OrderSms.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class OrderSmsReferenceRepository(OrderSmsDbContext context) : IOrderSmsReferenceRepository
{
    /// <inheritdoc />
    public Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<string?> GetCompanyNameAsync(Guid companyId, CancellationToken cancellationToken = default)
        => context.Companies.AsNoTracking()
            .Where(c => c.Id == companyId)
            .Select(c => (string?)c.Name)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<List<OrderSmsExtensionOption>> GetExtensionOptionsAsync(
        Guid companyId,
        string categoryCode,
        IReadOnlyCollection<string>? supportedCodes,
        CancellationToken cancellationToken = default)
    {
        var rows = await (from ce in context.CompanyExtensions.AsNoTracking()
                          join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                          where ce.CompanyId == companyId && d.IsActive && d.CategoryCode == categoryCode
                          orderby ce.Priority, d.Name
                          select new { ce.Id, ExtensionId = d.Id, d.Code, d.Name, ce.IsEnabled })
            .ToListAsync(cancellationToken);

        // Kodlar veritabanında serbest yazılır ("İkas"); destek kontrolü normalize edilmiş kodla yapılır.
        return rows
            .Select(r => new OrderSmsExtensionOption(
                r.Id,
                r.ExtensionId,
                r.Code,
                r.Name,
                r.IsEnabled,
                supportedCodes is null || supportedCodes.Contains(OrderSmsProviderCode.Normalize(r.Code))))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<List<OrderSmsAddableExtension>> GetAddableExtensionsAsync(
        Guid companyId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.ExtensionDefinitions.AsNoTracking()
            .Where(d => d.IsActive && d.CategoryCode == categoryCode
                        && !context.CompanyExtensions.Any(ce => ce.CompanyId == companyId && ce.ExtensionId == d.Id))
            .OrderBy(d => d.Name)
            .Select(d => new { d.Id, d.Code, d.Name })
            .ToListAsync(cancellationToken);

        return rows
            .Where(r => supportedCodes.Contains(OrderSmsProviderCode.Normalize(r.Code)))
            .Select(r => new OrderSmsAddableExtension(r.Id, r.Code, r.Name))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<OrderSmsCompanyExtensionInfo?> GetCompanyExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var row = await (from ce in context.CompanyExtensions.AsNoTracking()
                         join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                         where ce.Id == companyExtensionId
                         select new { CompanyExtension = ce, Definition = d })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
            return null;

        var (companyExtension, definition) = (row.CompanyExtension, row.Definition);
        return new OrderSmsCompanyExtensionInfo(
            companyExtension.Id,
            companyExtension.CompanyId,
            definition.Id,
            definition.Code,
            definition.Name,
            definition.CategoryCode,
            companyExtension.IsEnabled && definition.IsActive,
            ExtensionConnectionReadiness.IsReady(definition.Code, companyExtension.IsConnectionTestPassed, companyExtension.IsLegacyConnection),
            companyExtension.IsConnectionTestPassed);
    }

    /// <inheritdoc />
    public Task<bool> IsWebhookConfiguredAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.CompanyExtensionWebhooks.AsNoTracking()
            .AnyAsync(w => w.CompanyExtensionId == companyExtensionId && w.PasswordHash != null && w.PasswordHash != "", cancellationToken);

    /// <inheritdoc />
    public Task<bool> HasWebhookTokenAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.CompanyExtensionWebhooks.AsNoTracking()
            .AnyAsync(w => w.CompanyExtensionId == companyExtensionId, cancellationToken);

    /// <inheritdoc />
    public IQueryable<OrderSmsExtensionWebhookEventRef> GetExtensionWebhookEvents(Guid companyId, IReadOnlyCollection<string> resources)
        => context.ExtensionWebhookEvents.AsNoTracking()
            .Where(e => e.CompanyId == companyId && resources.Contains(e.Resource));

    /// <inheritdoc />
    public Task<string?> GetAssistantOrderSourceAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.AssistantWidgets.AsNoTracking()
            .Where(w => w.CompanyExtensionId == companyExtensionId)
            .Select(w => w.OrderSourceName)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<List<OrderSmsCargoOption>> GetCargoOptionsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var enabledIds = await context.CompanyExtensions.AsNoTracking()
            .Where(ce => ce.CompanyId == companyId && ce.IsEnabled)
            .Select(ce => ce.ExtensionId)
            .ToListAsync(cancellationToken);

        var cargos = await context.ExtensionDefinitions.AsNoTracking()
            .Where(d => d.IsActive && d.CategoryCode == OrderSmsCodes.ExtensionCategories.Cargo)
            .Select(d => new { d.Id, d.Name })
            .ToListAsync(cancellationToken);

        return cargos
            .Select(c => new OrderSmsCargoOption(c.Id, c.Name, enabledIds.Contains(c.Id)))
            .OrderByDescending(c => c.IsEnabledForCompany)
            .ThenBy(c => c.Name, StringComparer.Create(OrderSmsProviderCode.TurkishCulture, ignoreCase: true))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, string>> GetExtensionNamesAsync(IReadOnlyCollection<Guid> extensionIds, CancellationToken cancellationToken = default)
    {
        if (extensionIds.Count == 0)
            return [];

        return await context.ExtensionDefinitions.AsNoTracking()
            .Where(d => extensionIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Name, cancellationToken);
    }

    /// <inheritdoc />
    public Task<OrderSmsExtensionRef?> GetEnabledCargoAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default)
        => context.ExtensionDefinitions.AsNoTracking()
            .Where(d => d.Id == extensionId && d.IsActive && d.CategoryCode == OrderSmsCodes.ExtensionCategories.Cargo
                        && context.CompanyExtensions.Any(ce => ce.CompanyId == companyId && ce.ExtensionId == d.Id && ce.IsEnabled))
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<List<OrderSmsDispatchTarget>> GetDispatchTargetsAsync(Guid? companyId = null, CancellationToken cancellationToken = default)
    {
        var rows = await (from s in context.Set<OrderSmsSetting>().AsNoTracking()
                          join src in context.CompanyExtensions.AsNoTracking() on s.SourceCompanyExtensionId equals (Guid?)src.Id
                          join srcDef in context.ExtensionDefinitions.AsNoTracking() on src.ExtensionId equals srcDef.Id
                          join sms in context.CompanyExtensions.AsNoTracking() on s.SmsCompanyExtensionId equals (Guid?)sms.Id
                          join smsDef in context.ExtensionDefinitions.AsNoTracking() on sms.ExtensionId equals smsDef.Id
                          where ((companyId == null && s.IsEnabled) || (companyId != null && s.CompanyId == companyId))
                                && src.CompanyId == s.CompanyId && src.IsEnabled && srcDef.IsActive
                                && sms.CompanyId == s.CompanyId && sms.IsEnabled && smsDef.IsActive
                          select new
                          {
                              s.CompanyId,
                              SourceId = src.Id,
                              SourceCode = srcDef.Code,
                              SmsId = sms.Id,
                              SmsCode = smsDef.Code,
                              s.ActivatedDate,
                              s.LookbackHours,
                              s.IsQuietHoursEnabled,
                              s.QuietHoursStart,
                              s.QuietHoursEnd,
                          })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new OrderSmsDispatchTarget(
                r.CompanyId,
                r.SourceId,
                OrderSmsProviderCode.Normalize(r.SourceCode),
                r.SmsId,
                OrderSmsProviderCode.Normalize(r.SmsCode),
                r.ActivatedDate,
                r.LookbackHours,
                r.IsQuietHoursEnabled ? new OrderSmsQuietHours(r.QuietHoursStart, r.QuietHoursEnd) : null))
            .ToList();
    }
}
