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
        private readonly IRoleMenuRepository _roleMenuRepository;
        private readonly ICompanyAccessService _companyAccess;
        private readonly NotificationSmsTerminalStore _smsTerminals;
        private readonly IReadOnlyList<IPushNotificationTypeProvider> _providers;
        private readonly MailingOptions _mailingOptions;
        private readonly NotificationSmsOptions _smsOptions;

        public PushNotificationSettingService(
            IPushNotificationTypeRepository typeRepository,
            ICompanyPushNotificationSettingRepository settingRepository,
            IUserRepository userRepository,
            IRoleMenuRepository roleMenuRepository,
            ICompanyAccessService companyAccess,
            NotificationSmsTerminalStore smsTerminals,
            IEnumerable<IPushNotificationTypeProvider> providers,
            IOptions<MailingOptions> mailingOptions,
            IOptions<NotificationSmsOptions> smsOptions)
        {
            _typeRepository = typeRepository;
            _settingRepository = settingRepository;
            _userRepository = userRepository;
            _roleMenuRepository = roleMenuRepository;
            _companyAccess = companyAccess;
            _smsTerminals = smsTerminals;
            _providers = providers.OrderBy(p => p.SortOrder).ToList();
            _mailingOptions = mailingOptions.Value;
            _smsOptions = smsOptions.Value;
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
            var terminalRequests = (request.SmsTerminals ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t.AppCode))
                .GroupBy(t => t.AppCode.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Last().CompanyExtensionId, StringComparer.OrdinalIgnoreCase);
            if (requested.Count == 0 && terminalRequests.Count == 0)
                return await BuildResponseAsync(companyId, null, cancellationToken);

            var codes = requested.Select(s => s.Code).ToList();
            var types = await _typeRepository.GetWhere(t => codes.Contains(t.Code) && t.IsActive, tracking: false)
                .ToDictionaryAsync(t => t.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
            foreach (var item in requested.Where(item => !types.ContainsKey(item.Code)))
                throw AppErrors.PushNotificationTypeNotFound(item.Code);

            var now = DateTime.UtcNow;
            await SaveSmsTerminalsAsync(userId, companyId, requested, types, terminalRequests, now, cancellationToken);

            var typeIds = types.Values.Select(t => t.Id).ToList();
            var existing = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId && typeIds.Contains(s.TypeId))
                .ToDictionaryAsync(s => s.TypeId, cancellationToken);

            foreach (var item in requested)
            {
                var type = types[item.Code];
                var parameterValue = ValidateParameter(type, item.ParameterValue);
                if (existing.TryGetValue(type.Id, out var setting))
                {
                    setting.IsEnabled = item.IsEnabled;
                    setting.IsEmailEnabled = type.SupportsEmail && (item.IsEmailEnabled ?? setting.IsEmailEnabled);
                    setting.IsSmsEnabled = type.SupportsSms && (item.IsSmsEnabled ?? setting.IsSmsEnabled);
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
                    IsSmsEnabled = type.SupportsSms && item.IsSmsEnabled == true,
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
                type.SupportsSms = definition.SupportsSms;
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

        /// <summary>
        /// İstenen SMS terminallerini yazar ve SMS'i açılan (ya da terminali değişen) uygulamayı denetler: kayıttan sonra SMS'i açık
        /// bildirimi olan uygulamanın terminali şirkette açık olmalıdır. SMS'i olmayan uygulamanın terminali yok sayılır.
        /// </summary>
        private async Task SaveSmsTerminalsAsync(Guid userId, Guid companyId, List<PushNotificationTypeSettingRequest> requested,
            Dictionary<string, PushNotificationType> types, Dictionary<string, Guid?> terminalRequests, DateTime now,
            CancellationToken cancellationToken)
        {
            var appCodes = requested
                .Where(r => r.IsSmsEnabled == true && types[r.Code].SupportsSms)
                .Select(r => types[r.Code].AppCode)
                .Concat(terminalRequests.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (appCodes.Count == 0)
                return;

            var smsTypes = await _typeRepository.GetWhere(t => appCodes.Contains(t.AppCode) && t.IsActive && t.SupportsSms, tracking: false)
                .Select(t => new { t.Id, t.Code, t.AppCode })
                .ToListAsync(cancellationToken);
            var smsTypeIds = smsTypes.Select(t => t.Id).ToList();
            var savedOn = (await _settingRepository
                    .GetWhere(s => s.CompanyId == companyId && smsTypeIds.Contains(s.TypeId) && s.IsSmsEnabled, tracking: false)
                    .Select(s => s.TypeId)
                    .ToListAsync(cancellationToken))
                .ToHashSet();
            var requestedSms = requested.Where(r => r.IsSmsEnabled is not null)
                .ToDictionary(r => r.Code, r => r.IsSmsEnabled!.Value, StringComparer.OrdinalIgnoreCase);
            var terminals = await _smsTerminals.GetTerminalsAsync(companyId, cancellationToken);
            var selections = await _smsTerminals.GetSelectionsAsync(companyId, appCodes, tracking: true, cancellationToken);

            foreach (var appCode in appCodes)
            {
                var appTypes = smsTypes.Where(t => string.Equals(t.AppCode, appCode, StringComparison.OrdinalIgnoreCase)).ToList();
                if (appTypes.Count == 0)
                    continue;

                var hasRequest = terminalRequests.TryGetValue(appCode, out var requestedId);
                var terminalId = hasRequest ? requestedId : selections.GetValueOrDefault(appCode)?.CompanyExtensionId;
                if (hasRequest && requestedId is { } id && terminals.All(t => t.CompanyExtensionId != id))
                    throw AppErrors.NotificationSmsTerminalInvalid;

                var isSmsOn = appTypes.Any(t => requestedSms.TryGetValue(t.Code, out var on) ? on : savedOn.Contains(t.Id));
                if (isSmsOn && !terminals.Any(t => t.CompanyExtensionId == terminalId && t.IsEnabled))
                    throw AppErrors.NotificationSmsTerminalRequired(AppNameOf(appCode));

                if (hasRequest)
                    _smsTerminals.Select(selections, companyId, appTypes[0].AppCode, requestedId, userId, now);
            }
        }

        private string AppNameOf(string appCode) =>
            _providers.FirstOrDefault(p => string.Equals(p.AppCode, appCode, StringComparison.OrdinalIgnoreCase))?.AppName ?? appCode;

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
            var sms = await BuildSmsAsync(companyId, types, cancellationToken);
            var apps = types
                .GroupBy(t => t.AppCode, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var (name, order) = appNames.TryGetValue(g.Key, out var app) ? app : (g.Key, int.MaxValue);
                    return (Order: order, Response: new PushNotificationAppSettingsResponse(g.Key, name,
                        g.Select(t => MapToResponse(t, settings.GetValueOrDefault(t.Id))).ToList(),
                        sms.GetValueOrDefault(g.Key)));
                })
                .OrderBy(m => m.Order)
                .Select(m => m.Response)
                .ToList();

            return new PushNotificationSettingsResponse(companyId, apps, _mailingOptions.NotificationDailyLimit, _smsOptions.DailyLimit);
        }

        /// <summary>SMS'i olan uygulamaların terminal seçimi ve bildirimi alan kullanıcıların telefon durumu.</summary>
        private async Task<Dictionary<string, PushNotificationAppSmsResponse>> BuildSmsAsync(
            Guid companyId, List<PushNotificationType> types, CancellationToken cancellationToken)
        {
            var smsApps = types.Where(t => t.SupportsSms)
                .GroupBy(t => t.AppCode, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var result = new Dictionary<string, PushNotificationAppSmsResponse>(StringComparer.OrdinalIgnoreCase);
            if (smsApps.Count == 0)
                return result;

            var terminals = (await _smsTerminals.GetTerminalsAsync(companyId, cancellationToken))
                .Select(t => new NotificationSmsTerminalResponse(t.CompanyExtensionId, t.Name, t.IsEnabled))
                .ToList();
            var selections = await _smsTerminals.GetSelectionsAsync(companyId, smsApps.Select(g => g.Key).ToList(), tracking: false, cancellationToken);
            foreach (var app in smsApps)
            {
                var recipients = NotificationRecipients.Query(_userRepository, _roleMenuRepository, companyId, app.Select(t => t.MenuUrl));
                var withPhone = await recipients.CountAsync(u => u.PhoneNumber != null && u.PhoneNumber != "", cancellationToken);
                var withoutPhone = await recipients.CountAsync(u => u.PhoneNumber == null || u.PhoneNumber == "", cancellationToken);
                result[app.Key] = new PushNotificationAppSmsResponse(
                    selections.GetValueOrDefault(app.Key)?.CompanyExtensionId, terminals, withPhone, withoutPhone);
            }

            return result;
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
                type.SupportsEmail && setting is { IsEmailEnabled: true },
                type.SupportsSms,
                type.SupportsSms && setting is { IsSmsEnabled: true });
        }
    }
}
