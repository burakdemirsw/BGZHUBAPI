using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Exceptions;
using Extension.Application.DTOs.BackgroundJobExtensionSettings;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// İş parametresi ↔ extension ayar tanımı bağları ve şirket bazında parametre değeri çözümü.
    /// Parametre ile ayar tanımı Id ile bağlıdır. Şirket değeri dbo.CompanyExtensionSettings'te (ExtensionId, Key) ile
    /// tutulduğu için tanımın anahtarıyla SQL'de eşlenir; kodda sabit ayar anahtarı yoktur.
    /// </summary>
    public class BackgroundJobExtensionSettingService : IBackgroundJobExtensionSettingService
    {
        private readonly IBackgroundJobExtensionSettingRepository _linkRepository;
        private readonly IBackgroundJobSettingDefinitionRepository _jobSettingDefinitionRepository;
        private readonly IExtensionSettingDefinitionRepository _extensionSettingDefinitionRepository;
        private readonly ICompanyExtensionSettingRepository _companyExtensionSettingRepository;

        public BackgroundJobExtensionSettingService(
            IBackgroundJobExtensionSettingRepository linkRepository,
            IBackgroundJobSettingDefinitionRepository jobSettingDefinitionRepository,
            IExtensionSettingDefinitionRepository extensionSettingDefinitionRepository,
            ICompanyExtensionSettingRepository companyExtensionSettingRepository)
        {
            _linkRepository = linkRepository;
            _jobSettingDefinitionRepository = jobSettingDefinitionRepository;
            _extensionSettingDefinitionRepository = extensionSettingDefinitionRepository;
            _companyExtensionSettingRepository = companyExtensionSettingRepository;
        }

        /// <inheritdoc />
        public async Task<List<BackgroundJobExtensionSettingResponse>> GetLinksAsync(string jobCode, string jobSettingKey, CancellationToken cancellationToken = default)
        {
            var jobSettingDefinitionId = await FindJobSettingDefinitionIdAsync(jobCode, jobSettingKey, cancellationToken);

            return await _linkRepository
                .GetWhere(l => l.BackgroundJobSettingDefinitionId == jobSettingDefinitionId, tracking: false)
                .OrderBy(l => l.ExtensionSettingDefinition.Extension.Code)
                .Select(ProjectToResponse())
                .ToListAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task<BackgroundJobExtensionSettingResponse> AddLinkAsync(string jobCode, string jobSettingKey, CreateBackgroundJobExtensionSettingRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var jobSettingDefinitionId = await FindJobSettingDefinitionIdAsync(jobCode, jobSettingKey, cancellationToken);
            var extensionSetting = await _extensionSettingDefinitionRepository
                .GetWhere(d => d.Id == request.ExtensionSettingDefinitionId, tracking: false)
                .Select(d => new { d.Id, d.ExtensionId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.ExtensionSettingDefinitionNotFound;

            var existingLinks = await _linkRepository
                .GetWhere(l => l.BackgroundJobSettingDefinitionId == jobSettingDefinitionId, tracking: false)
                .Select(l => new { l.ExtensionSettingDefinitionId, l.ExtensionSettingDefinition.ExtensionId })
                .ToListAsync(cancellationToken);

            if (existingLinks.Any(l => l.ExtensionSettingDefinitionId == extensionSetting.Id))
                throw AppErrors.BackgroundJobExtensionSettingAlreadyExists;

            // Bir extension'da parametrenin tek karşılığı olur; aksi hâlde hangi değerin geçerli olduğu belirsizleşir.
            if (existingLinks.Any(l => l.ExtensionId == extensionSetting.ExtensionId))
                throw AppErrors.BackgroundJobExtensionSettingDuplicateExtension;

            var now = DateTime.UtcNow;
            var link = new BackgroundJobExtensionSetting
            {
                Id = Guid.NewGuid(),
                BackgroundJobSettingDefinitionId = jobSettingDefinitionId,
                ExtensionSettingDefinitionId = extensionSetting.Id,
                CreatedDate = now,
                UpdatedDate = now
            };
            await _linkRepository.AddAsync(link);
            await _linkRepository.SaveChangesAsync();

            return await _linkRepository
                .GetWhere(l => l.Id == link.Id, tracking: false)
                .Select(ProjectToResponse())
                .FirstAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task RemoveLinkAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var link = await _linkRepository.GetByIdAsync(id)
                ?? throw AppErrors.BackgroundJobExtensionSettingNotFound;

            _linkRepository.Remove(link);
            await _linkRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<Dictionary<Guid, string?>> ResolveCompanyValuesAsync(
            string jobCode, string jobSettingKey, IReadOnlyCollection<CompanyExtensionTarget> targets, CancellationToken cancellationToken = default)
        {
            var result = targets.ToDictionary(t => t.CompanyExtensionId, _ => (string?)null);
            if (targets.Count == 0)
                return result;

            var jobSetting = await _jobSettingDefinitionRepository
                .GetWhere(d => d.BackgroundJob.Code == jobCode && d.Key == jobSettingKey, tracking: false)
                .Select(d => new { d.Id, d.IsActive, d.DefaultValue, Value = d.Settings.Select(s => s.Value).FirstOrDefault() })
                .FirstOrDefaultAsync(cancellationToken);

            // Parametre tanımsız veya pasifse şirket bazında ezme de yapılmaz; çağıran appsettings değerini kullanır.
            if (jobSetting is null || !jobSetting.IsActive)
                return result;

            var jobValue = NullIfEmpty(jobSetting.Value) ?? NullIfEmpty(jobSetting.DefaultValue);

            var links = await _linkRepository
                .GetWhere(l => l.BackgroundJobSettingDefinitionId == jobSetting.Id && l.ExtensionSettingDefinition.IsActive, tracking: false)
                .Select(l => new { l.ExtensionSettingDefinition.ExtensionId, l.ExtensionSettingDefinition.Key, l.ExtensionSettingDefinition.DefaultValue })
                .ToListAsync(cancellationToken);
            var linkByExtension = links
                .GroupBy(l => l.ExtensionId)
                .ToDictionary(g => g.Key, g => g.First());

            var companyValues = new Dictionary<(Guid CompanyId, Guid ExtensionId, string Key), string?>();
            if (linkByExtension.Count > 0)
            {
                var companyIds = targets.Select(t => t.CompanyId).Distinct().ToList();
                var extensionIds = linkByExtension.Keys.ToList();
                var keys = links.Select(l => l.Key).Distinct().ToList();

                var rows = await _companyExtensionSettingRepository
                    .GetWhere(s => companyIds.Contains(s.CompanyId) && extensionIds.Contains(s.ExtensionId) && keys.Contains(s.Key), tracking: false)
                    .Select(s => new { s.CompanyId, s.ExtensionId, s.Key, s.Value })
                    .ToListAsync(cancellationToken);

                foreach (var row in rows)
                    companyValues[(row.CompanyId, row.ExtensionId, row.Key.ToLowerInvariant())] = row.Value;
            }

            foreach (var target in targets)
            {
                if (!linkByExtension.TryGetValue(target.ExtensionId, out var link))
                {
                    result[target.CompanyExtensionId] = jobValue;
                    continue;
                }

                companyValues.TryGetValue((target.CompanyId, target.ExtensionId, link.Key.ToLowerInvariant()), out var companyValue);
                result[target.CompanyExtensionId] = NullIfEmpty(companyValue) ?? NullIfEmpty(link.DefaultValue) ?? jobValue;
            }

            return result;
        }

        private async Task<Guid> FindJobSettingDefinitionIdAsync(string jobCode, string jobSettingKey, CancellationToken cancellationToken)
        {
            var code = jobCode?.Trim() ?? string.Empty;
            var key = jobSettingKey?.Trim() ?? string.Empty;

            var id = await _jobSettingDefinitionRepository
                .GetWhere(d => d.BackgroundJob.Code == code && d.Key == key, tracking: false)
                .Select(d => (Guid?)d.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return id ?? throw AppErrors.BackgroundJobSettingNotFound(code, key);
        }

        private static System.Linq.Expressions.Expression<Func<BackgroundJobExtensionSetting, BackgroundJobExtensionSettingResponse>> ProjectToResponse() =>
            l => new BackgroundJobExtensionSettingResponse(
                l.Id,
                l.BackgroundJobSettingDefinitionId,
                l.BackgroundJobSettingDefinition.BackgroundJob.Code,
                l.BackgroundJobSettingDefinition.Key,
                l.ExtensionSettingDefinitionId,
                l.ExtensionSettingDefinition.ExtensionId,
                l.ExtensionSettingDefinition.Extension.Code,
                l.ExtensionSettingDefinition.Key,
                l.ExtensionSettingDefinition.DisplayName,
                l.ExtensionSettingDefinition.CategoryCode,
                l.ExtensionSettingDefinition.DefaultValue);

        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
