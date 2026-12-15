using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services
{
    /// <summary>
    /// Tüm WMS modüllerinin ortak işlem günlüğü.
    ///
    /// Yazma, çağıranın bağlamında değil <b>ayrı bir scope'ta</b> açılan <see cref="WmsDbContext"/> ile yapılır:
    /// aktarım transaction'ı geri alınsa bile hata izi tabloda kalır ve çağıranın change tracker'ı bozulmaz.
    /// Günlük yazılamazsa (ör. bağlantı koptu) hata yutulur ve yalnızca logger'a düşer; asıl iş akışı durmaz.
    /// </summary>
    public sealed class WmsOperationLogService : IWmsOperationLogService
    {
        private const int MaxPageSize = 500;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ICompanyDatabaseDirectory _companyDatabases;
        private readonly IWmsOperationLogRepository _logRepository;
        private readonly ILogger<WmsOperationLogService> _logger;

        public WmsOperationLogService(
            IServiceScopeFactory scopeFactory,
            ICompanyDatabaseDirectory companyDatabases,
            IWmsOperationLogRepository logRepository,
            ILogger<WmsOperationLogService> logger)
        {
            _scopeFactory = scopeFactory;
            _companyDatabases = companyDatabases;
            _logRepository = logRepository;
            _logger = logger;
        }

        /// <inheritdoc />
        public Task WriteAsync(WmsOperationLogEntry entry, Guid? userId = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return WriteRangeAsync([entry], userId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task WriteRangeAsync(IReadOnlyCollection<WmsOperationLogEntry> entries, Guid? userId = null, CancellationToken cancellationToken = default)
        {
            if (entries is null || entries.Count == 0)
                return;

            // Günlük, kaydın şirketinin veritabanına yazılır: şirket başına ayrı scope (bir scope tek veritabanına bağlanır).
            foreach (var companyEntries in entries.GroupBy(entry => entry.CompanyId))
            {
                try
                {
                    // Firma veritabanı olmayan şirketin günlüğü tutulmaz (yazacak yer yok)
                    if (!_companyDatabases.HasDatabase(companyEntries.Key))
                        continue;

                    using var scope = _scopeFactory.CreateScope();
                    scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(companyEntries.Key);
                    var context = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
                    var systemUserProvider = scope.ServiceProvider.GetRequiredService<IWmsSystemUserProvider>();
                    var ownerId = await systemUserProvider.ResolveAsync(userId, cancellationToken);
                    var now = DateTime.UtcNow;

                    context.AddRange(companyEntries.Select(entry => ToEntity(entry, ownerId, now)));
                    await context.SaveChangesAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    // Günlük, asıl işin sonucunu değiştirmez; yazılamazsa yalnızca uygulama loguna düşer.
                    _logger.LogWarning(ex, "WMS işlem günlüğü yazılamadı. Kayıt sayısı={Count}", companyEntries.Count());
                }
            }
        }

        /// <inheritdoc />
        public async Task<WmsOperationLogPage> GetPagedAsync(WmsOperationLogQuery query, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

            var logs = _logRepository.GetWhere(x => x.CompanyId == query.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(query.ModuleCode))
            {
                var moduleCode = query.ModuleCode.Trim();
                logs = logs.Where(x => x.ModuleCode == moduleCode);
            }
            if (query.SeverityCode is { } severityCode)
                logs = logs.Where(x => x.SeverityCode == severityCode);
            if (!string.IsNullOrWhiteSpace(query.Phase))
            {
                var phase = query.Phase.Trim();
                logs = logs.Where(x => x.Phase == phase);
            }
            if (!string.IsNullOrWhiteSpace(query.Code))
            {
                var code = query.Code.Trim();
                logs = logs.Where(x => x.Code == code);
            }
            if (!string.IsNullOrWhiteSpace(query.ExtensionCode))
            {
                var extensionCode = query.ExtensionCode.Trim();
                logs = logs.Where(x => x.ExtensionCode == extensionCode);
            }
            if (query.ApplicationId is { } applicationId)
                logs = logs.Where(x => x.ApplicationId == applicationId);
            if (!string.IsNullOrWhiteSpace(query.ExternalReference))
            {
                var externalReference = query.ExternalReference.Trim();
                logs = logs.Where(x => x.ExternalReference == externalReference);
            }
            if (query.StartDate is { } startDate)
                logs = logs.Where(x => x.OccurredDate >= startDate);
            if (query.EndDate is { } endDate)
                logs = logs.Where(x => x.OccurredDate <= endDate);

            var totalCount = await logs.CountAsync(cancellationToken);
            var items = await logs
                .OrderByDescending(x => x.OccurredDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return new WmsOperationLogPage(page, pageSize, totalCount, items.Select(MapToResponse).ToList());
        }

        private static WmsOperationLog ToEntity(WmsOperationLogEntry entry, Guid ownerId, DateTime now) => new()
        {
            Id = Guid.NewGuid(),
            CompanyId = entry.CompanyId,
            ModuleCode = entry.ModuleCode,
            SeverityCode = entry.SeverityCode,
            Phase = Truncate(entry.Phase, 30),
            Code = Truncate(entry.Code, 50),
            Message = Truncate(entry.Message, 1000) ?? string.Empty,
            Detail = entry.Detail,
            ApplicationCode = Truncate(entry.ApplicationCode, 10),
            ApplicationId = entry.ApplicationId,
            ExtensionCode = Truncate(entry.ExtensionCode, 50),
            CompanyExtensionId = entry.CompanyExtensionId,
            InboxId = entry.InboxId,
            ExternalReference = Truncate(entry.ExternalReference, 100),
            DurationMs = entry.DurationMs,
            OccurredDate = now,
            CreatedUserId = ownerId,
            LastUpdatedUserId = ownerId,
            CreatedDate = now,
            UpdatedDate = now
        };

        /// <summary>Kolon sınırını aşan metin kaydı düşürmesin diye kırpılır (günlük veri kaybettirmemelidir).</summary>
        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }

        private static WmsOperationLogResponse MapToResponse(WmsOperationLog log) => new(
            log.Id,
            log.CompanyId,
            log.ModuleCode,
            log.SeverityCode,
            log.Phase,
            log.Code,
            log.Message,
            log.Detail,
            log.ApplicationCode,
            log.ApplicationId,
            log.ExtensionCode,
            log.CompanyExtensionId,
            log.InboxId,
            log.ExternalReference,
            log.DurationMs,
            log.OccurredDate);
    }
}
