using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;
using CartReminder.Persistance.Context;
using Extension.Application.Services.ConnectionTest;
using Microsoft.EntityFrameworkCore;

namespace CartReminder.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class CartReminderReferenceRepository(CartReminderDbContext context) : ICartReminderReferenceRepository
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
    public async Task<List<CartReminderExtensionOption>> GetExtensionOptionsAsync(
        Guid companyId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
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
            .Select(r => new CartReminderExtensionOption(
                r.Id, r.ExtensionId, r.Code, r.Name, r.IsEnabled, supportedCodes.Contains(CartReminderText.NormalizeCode(r.Code))))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<List<CartReminderAddableExtension>> GetAddableExtensionsAsync(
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
            .Where(r => supportedCodes.Contains(CartReminderText.NormalizeCode(r.Code)))
            .Select(r => new CartReminderAddableExtension(r.Id, r.Code, r.Name))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<CartReminderCompanyExtensionInfo?> GetCompanyExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var row = await (from ce in context.CompanyExtensions.AsNoTracking()
                         join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                         where ce.Id == companyExtensionId
                         select new { CompanyExtension = ce, Definition = d })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
            return null;

        var (companyExtension, definition) = (row.CompanyExtension, row.Definition);
        return new CartReminderCompanyExtensionInfo(
            companyExtension.Id,
            companyExtension.CompanyId,
            CartReminderText.NormalizeCode(definition.Code),
            definition.Name,
            definition.CategoryCode,
            companyExtension.IsEnabled && definition.IsActive,
            ExtensionConnectionReadiness.IsReady(definition.Code, companyExtension.IsConnectionTestPassed, companyExtension.IsLegacyConnection),
            companyExtension.IsConnectionTestPassed);
    }

    /// <inheritdoc />
    public async Task<List<CartReminderTarget>> GetTargetsAsync(Guid? companyId = null, CancellationToken cancellationToken = default)
    {
        var rows = await (from s in context.Set<CartReminderSetting>().AsNoTracking()
                          join src in context.CompanyExtensions.AsNoTracking() on s.SourceCompanyExtensionId equals (Guid?)src.Id
                          join srcDef in context.ExtensionDefinitions.AsNoTracking() on src.ExtensionId equals srcDef.Id
                          join sms in context.CompanyExtensions.AsNoTracking() on s.SmsCompanyExtensionId equals (Guid?)sms.Id
                          join smsDef in context.ExtensionDefinitions.AsNoTracking() on sms.ExtensionId equals smsDef.Id
                          where ((companyId == null && s.IsEnabled) || (companyId != null && s.CompanyId == companyId))
                                && src.CompanyId == s.CompanyId && src.IsEnabled && srcDef.IsActive
                                && sms.CompanyId == s.CompanyId && sms.IsEnabled && smsDef.IsActive
                          select new { Setting = s, SourceId = src.Id, SourceCode = srcDef.Code, SmsCode = smsDef.Code })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new CartReminderTarget(
                r.Setting.CompanyId,
                r.SourceId,
                CartReminderText.NormalizeCode(r.SourceCode),
                CartReminderText.NormalizeCode(r.SmsCode),
                r.Setting.ActivatedDate,
                r.Setting.DelayMinutes,
                new CartReminderSendHours(r.Setting.SendStart, r.Setting.SendEnd),
                r.Setting.RequiresSmsPermission,
                r.Setting.MinimumOrderAmount,
                r.Setting.PhoneCooldownDays,
                r.Setting.Template,
                r.Setting.VoucherTemplate,
                r.Setting.StoreUrl))
            .ToList();
    }
}
