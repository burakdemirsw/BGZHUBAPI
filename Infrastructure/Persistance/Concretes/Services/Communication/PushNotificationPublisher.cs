#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Helpers;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class PushNotificationPublisher : IPushNotificationPublisher
    {
        private const int ReferenceKeyMaxLength = 200;

        private readonly IPushNotificationTypeRepository _typeRepository;
        private readonly ICompanyPushNotificationSettingRepository _settingRepository;
        private readonly IPushNotificationLogRepository _logRepository;
        private readonly IPushSubscriptionRepository _subscriptionRepository;
        private readonly IUserRepository _userRepository;
        private readonly IRoleMenuRepository _roleMenuRepository;
        private readonly INotificationInboxService _inboxService;
        private readonly IPushQueue _queue;
        private readonly ILogger<PushNotificationPublisher> _logger;

        public PushNotificationPublisher(
            IPushNotificationTypeRepository typeRepository,
            ICompanyPushNotificationSettingRepository settingRepository,
            IPushNotificationLogRepository logRepository,
            IPushSubscriptionRepository subscriptionRepository,
            IUserRepository userRepository,
            IRoleMenuRepository roleMenuRepository,
            INotificationInboxService inboxService,
            IPushQueue queue,
            ILogger<PushNotificationPublisher> logger)
        {
            _typeRepository = typeRepository;
            _settingRepository = settingRepository;
            _logRepository = logRepository;
            _subscriptionRepository = subscriptionRepository;
            _userRepository = userRepository;
            _roleMenuRepository = roleMenuRepository;
            _inboxService = inboxService;
            _queue = queue;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<PushNotificationTypeState> GetTypeStateAsync(Guid companyId, string typeCode, CancellationToken cancellationToken = default)
        {
            var type = await FindActiveTypeAsync(typeCode, cancellationToken);
            return type is null
                ? new PushNotificationTypeState(false, null)
                : await ResolveStateAsync(companyId, type, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<int> PublishAsync(PushNotificationMessage message, CancellationToken cancellationToken = default)
        {
            var type = await FindActiveTypeAsync(message.TypeCode, cancellationToken);
            if (type is null || !(await ResolveStateAsync(message.CompanyId, type, cancellationToken)).IsEnabled)
                return 0;

            // Alıcı yoksa kayıt da yazılmaz: sonradan bildirimi açan kullanıcıya (ör. süre bildirimi) yine gidebilsin
            var userIds = await FindRecipientsAsync(message.CompanyId, type.MenuUrl, message.RecipientUserIds, cancellationToken);
            if (userIds.Count == 0)
                return 0;

            await WriteLogAsync(message, userIds.Count, cancellationToken);
            // Cihaza gitmeden önce yazılır: bildirim gelince zili yenileyen ekran kaydı bulur
            await AddToInboxAsync(userIds, message, cancellationToken);
            _queue.Enqueue(new PushJob(userIds, message.Title, message.Body ?? string.Empty, message.Url, message.Tag));
            return userIds.Count;
        }

        /// <inheritdoc />
        public async Task<IReadOnlySet<string>> GetPublishedReferenceKeysAsync(Guid companyId, string typeCode,
            IReadOnlyCollection<string> referenceKeys, CancellationToken cancellationToken = default)
        {
            if (referenceKeys.Count == 0)
                return new HashSet<string>();

            var keys = referenceKeys.ToList();
            var published = await _logRepository
                .GetWhere(l => l.CompanyId == companyId && l.TypeCode == typeCode && l.ReferenceKey != null && keys.Contains(l.ReferenceKey), tracking: false)
                .Select(l => l.ReferenceKey!)
                .Distinct()
                .ToListAsync(cancellationToken);
            return published.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private Task<PushNotificationType?> FindActiveTypeAsync(string typeCode, CancellationToken cancellationToken) =>
            _typeRepository.GetWhere(t => t.Code == typeCode && t.IsActive, tracking: false).FirstOrDefaultAsync(cancellationToken);

        /// <summary>Şirketin seçimi; yoksa tipin varsayılanı.</summary>
        private async Task<PushNotificationTypeState> ResolveStateAsync(Guid companyId, PushNotificationType type, CancellationToken cancellationToken)
        {
            var setting = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId && s.TypeId == type.Id, tracking: false)
                .FirstOrDefaultAsync(cancellationToken);
            return new PushNotificationTypeState(
                setting?.IsEnabled ?? type.IsDefaultEnabled,
                setting?.ParameterValue ?? type.ParameterDefaultValue);
        }

        /// <summary>
        /// Şirketin aktif kullanıcılarından rolünde tipin menüsü bulunan ve en az bir cihazında bildirim açık olanlar.
        /// Menü adresi yetki kontrolündeki gibi başında / olan ve olmayan biçimiyle eşlenir. Kullanıcı listesi verilirse
        /// yalnız onların arasından seçilir.
        /// </summary>
        private async Task<List<Guid>> FindRecipientsAsync(Guid companyId, string menuUrl,
            IReadOnlyCollection<Guid>? onlyUserIds, CancellationToken cancellationToken)
        {
            var url = menuUrl.TrimStart('/').ToLowerInvariant();
            var urlWithSlash = "/" + url;
            var roleIds = _roleMenuRepository
                .GetWhere(rm => !rm.IsBlocked && !rm.Menu.IsBlocked
                    && (rm.Menu.Url.ToLower() == url || rm.Menu.Url.ToLower() == urlWithSlash), tracking: false)
                .Select(rm => rm.RoleId);
            var subscribedUserIds = _subscriptionRepository.GetAll(tracking: false).Select(s => s.UserId);

            var users = _userRepository
                .GetWhere(u => u.CompanyId == companyId && !u.IsBlocked
                    && subscribedUserIds.Contains(u.Id)
                    && u.RoleUsers.Any(ru => roleIds.Contains(ru.RoleId)), tracking: false);
            if (onlyUserIds is not null)
            {
                var allowedUserIds = onlyUserIds.ToList();
                users = users.Where(u => allowedUserIds.Contains(u.Id));
            }

            return await users
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
        }

        /// <summary>Bildirimi alıcıların uygulama içindeki listesine ekler; eklenemezse cihaza yine gider.</summary>
        private async Task AddToInboxAsync(List<Guid> userIds, PushNotificationMessage message, CancellationToken cancellationToken)
        {
            try
            {
                await _inboxService.AddAsync(userIds, message, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Bildirim uygulama içindeki listeye eklenemedi. CompanyId={CompanyId} TypeCode={TypeCode}",
                    message.CompanyId, message.TypeCode);
            }
        }

        private async Task WriteLogAsync(PushNotificationMessage message, int recipientCount, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var title = WebPushPolicy.Truncate(message.Title, WebPushPolicy.TitleMaxLength);
            var keys = message.ReferenceKeys is { Count: > 0 }
                ? message.ReferenceKeys.Select(k => (string?)WebPushPolicy.Truncate(k, ReferenceKeyMaxLength)).Distinct()
                : [null];

            await _logRepository.AddRangeAsync(keys.Select(key => new PushNotificationLog
            {
                Id = Guid.NewGuid(),
                CompanyId = message.CompanyId,
                TypeCode = message.TypeCode,
                ReferenceKey = key,
                Title = title,
                RecipientCount = recipientCount,
                CreatedDate = now,
                UpdatedDate = now
            }).ToList());
            await _logRepository.SaveChangesAsync();
        }
    }
}
