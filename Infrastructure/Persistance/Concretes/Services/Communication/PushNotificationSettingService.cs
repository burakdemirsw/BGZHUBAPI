#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.DTOs.PushNotification;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class PushNotificationSettingService : IPushNotificationSettingService
    {
        private readonly IPushNotificationTypeRepository _typeRepository;
        private readonly ICompanyPushNotificationSettingRepository _settingRepository;
        private readonly IUserRepository _userRepository;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IReadOnlyList<IPushNotificationTypeProvider> _providers;
        private readonly MailingOptions _mailingOptions;

        public PushNotificationSettingService(
            IPushNotificationTypeRepository typeRepository,
            ICompanyPushNotificationSettingRepository settingRepository,
            IUserRepository userRepository,
            ICompanyAccessService companyAccess,
            IEnumerable<IPushNotificationTypeProvider> providers,
            IOptions<MailingOptions> mailingOptions)
        {
            _typeRepository = typeRepository;
            _settingRepository = settingRepository;
            _userRepository = userRepository;
            _companyAccess = companyAccess;
            _providers = providers.OrderBy(p => p.SortOrder).ToList();
            _mailingOptions = mailingOptions.Value;
        }

        /// <inheritdoc />
        public async Task<PushNotificationSettingsResponse> GetAsync(Guid userId, PushNotificationSettingsRequest request,
            CancellationToken cancellationToken = default)
        {
            var companyId = await ResolveCompanyAsync(userId, request.CompanyId, cancellationToken);
            return await BuildResponseAsync(companyId, request.AppCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<PushNotificationSettingsResponse> SaveAsync(Guid userId, SavePushNotificationSettingsRequest request,
            CancellationToken cancellationToken = default)
        {
            var companyId = await ResolveCompanyAsync(userId, request.CompanyId, cancellationToken);
            var requested = (request.Settings ?? []).GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList();
            if (requested.Count == 0)
                return await BuildResponseAsync(companyId, null, cancellationToken);

            var codes = requested.Select(s => s.Code).ToList();
            var types = await _typeRepository.GetWhere(t => codes.Contains(t.Code) && t.IsActive, tracking: false)
                .ToDictionaryAsync(t => t.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
            var typeIds = types.Values.Select(t => t.Id).ToList();
            var existing = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId && typeIds.Contains(s.TypeId))
                .ToDictionaryAsync(s => s.TypeId, cancellationToken);

            var now = DateTime.UtcNow;
            foreach (var item in requested)
            {
                if (!types.TryGetValue(item.Code, out var type))
                    throw AppErrors.PushNotificationTypeNotFound(item.Code);

                var parameterValue = ValidateParameter(type, item.ParameterValue);
                if (existing.TryGetValue(type.Id, out var setting))
                {
                    setting.IsEnabled = item.IsEnabled;
                    setting.IsEmailEnabled = type.SupportsEmail && (item.IsEmailEnabled ?? setting.IsEmailEnabled);
                    setting.ParameterValue = parameterValue;
                    setting.UpdatedByUserId = userId;
                    setting.UpdatedDate = now;
                    continue;
                }

                await _settingRepository.AddAsync(new CompanyPushNotificationSetting
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    TypeId = type.Id,
                    IsEnabled = item.IsEnabled,
                    IsEmailEnabled = type.SupportsEmail && item.IsEmailEnabled == true,
                    ParameterValue = parameterValue,
                    UpdatedByUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }

            await _settingRepository.SaveChangesAsync();
            return await BuildResponseAsync(companyId, null, cancellationToken);
        }

        /// <inheritdoc />
        public async Task SyncTypesAsync(CancellationToken cancellationToken = default)
        {
            var definitions = _providers
                .SelectMany(p => p.Types.Select(t => (p.AppCode, Type: t)))
                .ToList();
            if (definitions.Count == 0)
                return;

            var existing = await _typeRepository.GetAll().ToDictionaryAsync(t => t.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
            var now = DateTime.UtcNow;
            foreach (var (appCode, definition) in definitions)
            {
                if (!existing.TryGetValue(definition.Code, out var type))
                {
                    type = new PushNotificationType { Id = Guid.NewGuid(), Code = definition.Code, IsActive = true, CreatedDate = now };
                    await _typeRepository.AddAsync(type);
                    existing[definition.Code] = type;
                }

                // Ad, açıklama ve ayar tanımı koddan gelir; tipi bütün şirketlerde kapatan IsActive veritabanında kalır
                type.AppCode = appCode;
                type.Name = definition.Name;
                type.Description = definition.Description;
                type.MenuUrl = definition.MenuUrl;
                type.IsDefaultEnabled = definition.IsDefaultEnabled;
                type.SupportsEmail = definition.SupportsEmail;
                type.SortOrder = definition.SortOrder;
                type.ParameterLabel = definition.Parameter?.Label;
                type.ParameterDescription = definition.Parameter?.Description;
                type.ParameterDataType = definition.Parameter?.DataType;
                type.ParameterDefaultValue = definition.Parameter?.DefaultValue;
                type.ParameterMinValue = definition.Parameter?.MinValue;
                type.ParameterMaxValue = definition.Parameter?.MaxValue;
                type.UpdatedDate = now;
            }

            await _typeRepository.SaveChangesAsync();
        }

        /// <summary>İstekte şirket yoksa kullanıcının şirketi; başka şirket yalnız Sistem Yöneticisi'ne.</summary>
        private async Task<Guid> ResolveCompanyAsync(Guid userId, Guid? requestedCompanyId, CancellationToken cancellationToken)
        {
            if (requestedCompanyId is { } companyId && companyId != Guid.Empty)
            {
                await _companyAccess.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);
                return companyId;
            }

            return await _userRepository.GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.CompanyNotFound;
        }

        private async Task<PushNotificationSettingsResponse> BuildResponseAsync(Guid companyId, string? appCode, CancellationToken cancellationToken)
        {
            var typeQuery = _typeRepository.GetWhere(t => t.IsActive, tracking: false);
            if (!string.IsNullOrWhiteSpace(appCode))
                typeQuery = typeQuery.Where(t => t.AppCode == appCode);

            var types = await typeQuery.OrderBy(t => t.SortOrder).ThenBy(t => t.Name).ToListAsync(cancellationToken);
            var typeIds = types.Select(t => t.Id).ToList();
            var settings = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId && typeIds.Contains(s.TypeId), tracking: false)
                .ToDictionaryAsync(s => s.TypeId, cancellationToken);

            var appNames = _providers.ToDictionary(p => p.AppCode, p => (p.AppName, p.SortOrder), StringComparer.OrdinalIgnoreCase);
            var apps = types
                .GroupBy(t => t.AppCode, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var (name, order) = appNames.TryGetValue(g.Key, out var app) ? app : (g.Key, int.MaxValue);
                    return (Order: order, Response: new PushNotificationAppSettingsResponse(g.Key, name,
                        g.Select(t => MapToResponse(t, settings.GetValueOrDefault(t.Id))).ToList()));
                })
                .OrderBy(m => m.Order)
                .Select(m => m.Response)
                .ToList();

            return new PushNotificationSettingsResponse(companyId, apps, _mailingOptions.NotificationDailyLimit);
        }

        private static int? ValidateParameter(PushNotificationType type, int? value)
        {
            if (type.ParameterDataType is null || value is null)
                return null;

            var min = type.ParameterMinValue ?? int.MinValue;
            var max = type.ParameterMaxValue ?? int.MaxValue;
            if (value < min || value > max)
                throw AppErrors.PushNotificationParameterInvalid(type.ParameterLabel ?? type.Name, min, max);
            return value;
        }

        private static PushNotificationTypeSettingResponse MapToResponse(PushNotificationType type, CompanyPushNotificationSetting? setting)
        {
            var parameter = type.ParameterDataType is null
                ? null
                : new PushNotificationParameterResponse(
                    type.ParameterLabel ?? type.Name,
                    type.ParameterDescription,
                    type.ParameterDataType,
                    type.ParameterDefaultValue ?? 0,
                    type.ParameterMinValue,
                    type.ParameterMaxValue,
                    setting?.ParameterValue ?? type.ParameterDefaultValue ?? 0);

            return new PushNotificationTypeSettingResponse(
                type.Code,
                type.Name,
                type.Description,
                setting?.IsEnabled ?? type.IsDefaultEnabled,
                type.IsDefaultEnabled,
                setting is not null,
                parameter,
                type.SupportsEmail,
                type.SupportsEmail && setting is { IsEmailEnabled: true });
        }
    }
}
