using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EventStatuses = Extension.Domain.Entities.ExtensionWebhookCodes.EventStatuses;

namespace Extension.Persistance.Concretes.Services.Webhook
{
    /// <inheritdoc />
    public class ExtensionWebhookService : IExtensionWebhookService
    {
        private const int ExternalIdMaxLength = 100;
        private const int PayloadMaxLength = 4000;
        private const int ResultMessageMaxLength = 1000;

        /// <summary>
        /// Siteye kaydedilen adreslerin başı. Yerel API de canlının adresini kaydeder: veritabanı ortaktır, siteye yerel adres yazılırsa
        /// canlının bildirimleri kesilir. Sunucudaki appsettings'te <c>ExtensionWebhooks:PublicApiBaseUrl</c> ile değiştirilir.
        /// </summary>
        private const string DefaultPublicApiBaseUrl = "https://hubapi.raftakip.com/api";
        private const string PublicApiBaseUrlSetting = "ExtensionWebhooks:PublicApiBaseUrl";

        private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);
        private const int CleanupBatchSize = 2000;
        private const int CleanupMaxRowsPerRun = 20000;
        private static long _lastCleanupTicks;

        private readonly ICompanyExtensionWebhookRepository _webhookRepository;
        private readonly ICompanyExtensionWebhookOldPasswordRepository _oldPasswordRepository;
        private readonly IExtensionWebhookEventRepository _eventRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IEnumerable<IExtensionWebhookHandler> _handlers;
        private readonly IEnumerable<IExtensionWebhookSubscriber> _subscribers;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ExtensionWebhookService> _logger;

        public ExtensionWebhookService(
            ICompanyExtensionWebhookRepository webhookRepository,
            ICompanyExtensionWebhookOldPasswordRepository oldPasswordRepository,
            IExtensionWebhookEventRepository eventRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            ICompanyAccessService companyAccess,
            IEnumerable<IExtensionWebhookHandler> handlers,
            IEnumerable<IExtensionWebhookSubscriber> subscribers,
            IConfiguration configuration,
            ILogger<ExtensionWebhookService> logger)
        {
            _webhookRepository = webhookRepository;
            _oldPasswordRepository = oldPasswordRepository;
            _eventRepository = eventRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _companyAccess = companyAccess;
            _handlers = handlers;
            _subscribers = subscribers;
            _configuration = configuration;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<ExtensionWebhookAckResponse> ReceiveAsync(ExtensionWebhookRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var provider = ExtensionCodeNormalizer.Normalize(request.ProviderCode);
            var resource = (request.Resource ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsSupported(provider, resource))
                throw AppErrors.ExtensionWebhookNotFound;

            var token = request.Token?.Trim();
            if (string.IsNullOrEmpty(token) || token.Length != ExtensionWebhookSecret.TokenLength)
                throw AppErrors.ExtensionWebhookUnauthorized;

            var webhook = await _webhookRepository
                .GetWhere(w => w.Token == token, tracking: false)
                .Select(w => new
                {
                    w.Id,
                    w.CompanyId,
                    w.CompanyExtensionId,
                    w.UserName,
                    w.PasswordHash,
                    ExtensionCode = w.CompanyExtension.Extension.Code,
                    w.CompanyExtension.IsEnabled,
                })
                .FirstOrDefaultAsync(cancellationToken);

            // Anahtar tek başına yeterlidir (sitenin gövde biçimi belgelenmemiştir); site kullanıcı adı / şifre
            // gönderiyorsa onlar da tutmalıdır.
            if (webhook is null || ExtensionCodeNormalizer.Normalize(webhook.ExtensionCode) != provider)
            {
                _logger.LogWarning("Eklenti bildirimi reddedildi: adres anahtarı hatalı. Provider={Provider}, Resource={Resource}", provider, resource);
                throw AppErrors.ExtensionWebhookUnauthorized;
            }

            var now = DateTime.UtcNow;
            var webhookEvent = new ExtensionWebhookEvent
            {
                Id = Guid.NewGuid(),
                CompanyId = webhook.CompanyId,
                CompanyExtensionId = webhook.CompanyExtensionId,
                ProviderCode = provider,
                Resource = resource,
                ExternalId = Truncate(ExtensionWebhookData.FindText(request.Data, ExternalIdFields(resource)), ExternalIdMaxLength),
                Payload = Truncate(request.Payload, PayloadMaxLength),
                CreatedDate = now,
                UpdatedDate = now,
            };

            var oldPasswordValidUntil = await UseOldPasswordAsync(webhook.Id, request.Password, webhook.PasswordHash, cancellationToken);
            if (FindCredentialMismatch(request, webhook.UserName, webhook.PasswordHash, oldPasswordValidUntil is not null) is { } mismatch)
            {
                _logger.LogWarning("Eklenti bildirimi reddedildi: {Reason} Provider={Provider}, Resource={Resource}", mismatch, provider, resource);
                await SaveRejectedEventAsync(webhookEvent, mismatch);
                throw AppErrors.ExtensionWebhookUnauthorized;
            }

            var outcome = webhook.IsEnabled
                ? await DispatchAsync(webhookEvent, request, cancellationToken)
                : new DispatchOutcome(EventStatuses.Ignored, false, "Eklenti şirkette kapalı; bildirim yalnız kaydedildi.");

            webhookEvent.StatusCode = outcome.Status;
            webhookEvent.ResultMessage = Truncate(
                oldPasswordValidUntil is { } validUntil ? $"{outcome.Message} (Site eski şifreyi gönderdi; {TurkeyText(validUntil)} sonrasında kabul edilmez.)" : outcome.Message,
                ResultMessageMaxLength);
            await _eventRepository.AddAsync(webhookEvent);
            await _eventRepository.SaveChangesAsync();

            await DeleteOldEventsAsync(cancellationToken);
            return new ExtensionWebhookAckResponse(outcome.IsHandled, outcome.Message);
        }

        /// <inheritdoc />
        public async Task<ExtensionWebhookInfoResponse> GetInfoAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default)
        {
            var extension = await GetAccessibleExtensionAsync(userId, companyExtensionId, cancellationToken);
            if (!ExtensionWebhookCodes.SupportedResources.TryGetValue(extension.ProviderCode, out var resources))
                return new ExtensionWebhookInfoResponse(companyExtensionId, extension.Name, extension.ProviderCode, false, false, null, null, [], null, 0, []);

            var webhook = await _webhookRepository
                .GetWhere(w => w.CompanyExtensionId == companyExtensionId, tracking: false)
                .Select(w => new { w.Id, w.Token, w.UserName, w.PasswordHash })
                .FirstOrDefaultAsync(cancellationToken);
            var oldPassword = webhook is null ? null : await GetOldPasswordInfoAsync(webhook.Id, cancellationToken);

            // Reddedilen istek sayılmaz: kart "bildirim geliyor" derken bilgilerin doğru girildiğini söyler. Metin koşulu
            // 1.0.0.52'nin "başarısız" koduyla yazdığı ret kayıtları içindir.
            var events = _eventRepository.GetWhere(
                e => e.CompanyExtensionId == companyExtensionId
                     && e.StatusCode != EventStatuses.Rejected
                     && (e.ResultMessage == null || !e.ResultMessage.StartsWith(ExtensionWebhookCodes.RejectedMessagePrefix)), tracking: false);
            var todayStart = TurkeyTodayStartUtc();
            var stats = (await events
                    .GroupBy(e => e.Resource)
                    .Select(g => new { Resource = g.Key, LastDate = g.Max(e => e.CreatedDate), TodayCount = g.Count(e => e.CreatedDate >= todayStart) })
                    .ToListAsync(cancellationToken))
                .Select(s => new ExtensionWebhookResourceStat(s.Resource, s.LastDate, s.TodayCount))
                .ToList();

            return new ExtensionWebhookInfoResponse(
                companyExtensionId,
                extension.Name,
                extension.ProviderCode,
                true,
                !string.IsNullOrEmpty(webhook?.PasswordHash),
                webhook?.Token,
                webhook?.UserName,
                resources,
                stats.Count > 0 ? stats.Max(s => s.LastReceivedDate) : null,
                stats.Sum(s => s.TodayCount),
                stats,
                oldPassword,
                ExtensionWebhookCodes.AutoRegisteredProviders.Contains(extension.ProviderCode));
        }

        /// <inheritdoc />
        public async Task<ExtensionWebhookCredentialsResponse> GenerateCredentialsAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default)
        {
            var extension = await GetAccessibleExtensionAsync(userId, companyExtensionId, cancellationToken);
            if (!ExtensionWebhookCodes.SupportedResources.ContainsKey(extension.ProviderCode))
                throw AppErrors.ExtensionWebhookNotSupported;

            var now = DateTime.UtcNow;
            var webhook = await _webhookRepository
                .GetWhere(w => w.CompanyExtensionId == companyExtensionId)
                .FirstOrDefaultAsync(cancellationToken);

            // Anahtar ve kullanıcı adı ilk seferde oluşur ve kalır: sitedeki satırların yalnız şifresi değişir.
            if (webhook is null)
            {
                webhook = new CompanyExtensionWebhook
                {
                    Id = Guid.NewGuid(),
                    CompanyId = extension.CompanyId,
                    CompanyExtensionId = companyExtensionId,
                    Token = ExtensionWebhookSecret.NewToken(),
                    UserName = ExtensionWebhookSecret.NewUserName(),
                    CreatedDate = now,
                };
                await _webhookRepository.AddAsync(webhook);
            }

            var oldPasswordValidUntil = await KeepOldPasswordAsync(webhook, now, cancellationToken);
            var password = ExtensionWebhookSecret.NewPassword();
            webhook.PasswordHash = ExtensionWebhookSecret.Hash(password);
            webhook.LastUpdatedUserId = userId;
            webhook.UpdatedDate = now;
            await _webhookRepository.SaveChangesAsync();

            _logger.LogInformation(
                "Eklenti bildirim şifresi oluşturuldu. CompanyId={CompanyId}, CompanyExtensionId={CompanyExtensionId}, UserId={UserId}",
                extension.CompanyId, companyExtensionId, userId);

            return new ExtensionWebhookCredentialsResponse(webhook.Token, webhook.UserName, password, oldPasswordValidUntil);
        }

        /// <inheritdoc />
        public async Task SubscribeAsync(Guid companyId, Guid companyExtensionId, IReadOnlyCollection<string> resources, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resources);

            var extension = await _companyExtensionRepository
                .GetWhere(c => c.Id == companyExtensionId && c.CompanyId == companyId, tracking: false)
                .Select(c => new { c.Extension.Name, c.Extension.Code })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyExtensionNotFound;

            var provider = ExtensionCodeNormalizer.Normalize(extension.Code);
            var subscriber = _subscribers.FirstOrDefault(s => ExtensionCodeNormalizer.Normalize(s.ProviderCode) == provider);
            if (subscriber is null || !ExtensionWebhookCodes.SupportedResources.TryGetValue(provider, out var supported))
                throw AppErrors.ExtensionWebhookNotSupported;

            var wanted = resources.Where(r => supported.Contains(r, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (wanted.Count == 0)
                return;

            var token = await EnsureTokenAsync(companyId, companyExtensionId, cancellationToken);
            var baseUrl = PublicApiBaseUrl();
            var endpoints = wanted
                .Select(r => new ExtensionWebhookEndpoint(r, $"{baseUrl}/integrations/{provider}/webhook/{r.ToLowerInvariant()}/{token}"))
                .ToList();

            try
            {
                await subscriber.SubscribeAsync(companyId, endpoints, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not AppException)
            {
                _logger.LogWarning(ex, "Bildirim adresleri siteye kaydedilemedi. CompanyExtensionId={CompanyExtensionId}, Provider={Provider}", companyExtensionId, provider);
                throw AppErrors.ExtensionWebhookSubscribeFailed(extension.Name, ex.Message);
            }

            _logger.LogInformation(
                "Bildirim adresleri siteye kaydedildi. CompanyExtensionId={CompanyExtensionId}, Provider={Provider}, Resources={Resources}",
                companyExtensionId, provider, string.Join(",", wanted));
        }

        /// <summary>
        /// Bağlantının adres anahtarı; yoksa oluşturur (siteye bizim kaydettiğimiz adreslerde kullanıcı adı / şifre kullanılmaz, yalnız
        /// anahtar). Anahtar ilk seferden sonra değişmez: sitede kayıtlı adresler bozulmaz.
        /// </summary>
        private async Task<string> EnsureTokenAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
        {
            var token = await _webhookRepository
                .GetWhere(w => w.CompanyExtensionId == companyExtensionId, tracking: false)
                .Select(w => w.Token)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrEmpty(token))
                return token;

            var now = DateTime.UtcNow;
            var webhook = new CompanyExtensionWebhook
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CompanyExtensionId = companyExtensionId,
                Token = ExtensionWebhookSecret.NewToken(),
                UserName = ExtensionWebhookSecret.NewUserName(),
                CreatedDate = now,
                UpdatedDate = now,
            };
            await _webhookRepository.AddAsync(webhook);
            await _webhookRepository.SaveChangesAsync();
            return webhook.Token;
        }

        private string PublicApiBaseUrl()
            => (_configuration[PublicApiBaseUrlSetting] is { Length: > 0 } configured ? configured : DefaultPublicApiBaseUrl).Trim().TrimEnd('/');

        /// <summary>
        /// Değiştirilecek şifreyi süreli olarak saklar, süresi dolanları siler; kaydı çağıran yapar (yeni şifreyle aynı
        /// işlemde). Art arda yenilemede her şifre kendi süresince geçerli kalır: site hangisini gönderiyorsa kabul edilir.
        /// </summary>
        private async Task<DateTime?> KeepOldPasswordAsync(CompanyExtensionWebhook webhook, DateTime now, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(webhook.PasswordHash))
                return null;

            var expired = await _oldPasswordRepository
                .GetWhere(p => p.CompanyExtensionWebhookId == webhook.Id && p.ExpiresAt <= now)
                .ToListAsync(cancellationToken);
            _oldPasswordRepository.RemoveRange(expired);

            var validUntil = now.AddHours(ExtensionWebhookCodes.OldPasswordHours);
            await _oldPasswordRepository.AddAsync(new CompanyExtensionWebhookOldPassword
            {
                Id = Guid.NewGuid(),
                CompanyExtensionWebhookId = webhook.Id,
                PasswordHash = webhook.PasswordHash,
                ExpiresAt = validUntil,
                CreatedDate = now,
                UpdatedDate = now,
            });
            return validUntil;
        }

        /// <summary>
        /// Gelen şifre geçerli olan değil ama süresi dolmamış eski bir şifreyse kullanıldığını yazar ve son geçerlilik anını
        /// döner; değilse null.
        /// </summary>
        private async Task<DateTime?> UseOldPasswordAsync(Guid webhookId, string? password, string? currentHash, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(password) || ExtensionWebhookSecret.Verify(password, currentHash))
                return null;

            var now = DateTime.UtcNow;
            var candidates = await _oldPasswordRepository
                .GetWhere(p => p.CompanyExtensionWebhookId == webhookId && p.ExpiresAt > now, tracking: false)
                .Select(p => new { p.Id, p.PasswordHash, p.ExpiresAt })
                .ToListAsync(cancellationToken);
            var match = candidates.FirstOrDefault(p => ExtensionWebhookSecret.Verify(password, p.PasswordHash));
            if (match is null)
                return null;

            await _oldPasswordRepository
                .GetWhere(p => p.Id == match.Id, tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.LastUsedDate, now).SetProperty(p => p.UpdatedDate, now), cancellationToken);
            return match.ExpiresAt;
        }

        /// <summary>Sitenin en son gönderdiği eski şifre; hiçbiri gönderilmediyse en geç dolacak olan, yoksa null.</summary>
        private async Task<ExtensionWebhookOldPasswordInfo?> GetOldPasswordInfoAsync(Guid webhookId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return await _oldPasswordRepository
                .GetWhere(p => p.CompanyExtensionWebhookId == webhookId && p.ExpiresAt > now, tracking: false)
                .OrderByDescending(p => p.LastUsedDate)
                .ThenByDescending(p => p.ExpiresAt)
                .Select(p => new ExtensionWebhookOldPasswordInfo(p.ExpiresAt, p.LastUsedDate))
                .FirstOrDefaultAsync(cancellationToken);
        }

        /// <summary>
        /// Sitenin gönderdiği kullanıcı adı / şifre tutmuyorsa nedeni, tutuyorsa (ya da gönderilmediyse) null. Nedende
        /// değerlerin kendisi yazılmaz; yalnız hangisinin tutmadığı ve uzunluklar.
        /// </summary>
        private static string? FindCredentialMismatch(ExtensionWebhookRequest request, string expectedUserName, string? passwordHash, bool isOldPassword)
        {
            var reasons = new List<string>(2);

            if (request.UserName?.Trim() is { } userName && !string.Equals(userName, expectedUserName, StringComparison.Ordinal))
            {
                var detail = string.Equals(userName, expectedUserName, StringComparison.OrdinalIgnoreCase) ? ", yalnız büyük / küçük harf farklı" : "";
                reasons.Add($"kullanıcı adı tutmadı (gelen {userName.Length}, beklenen {expectedUserName.Length} karakter{detail})");
            }

            if (!isOldPassword && request.Password is { } password && !ExtensionWebhookSecret.Verify(password, passwordHash))
            {
                var normalized = string.Concat(password.Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();
                var detail = ExtensionWebhookSecret.Verify(normalized, passwordHash) ? ", yalnız boşluk ya da büyük / küçük harf farklı" : "";
                reasons.Add($"şifre tutmadı (gelen {password.Length}, beklenen {ExtensionWebhookSecret.PasswordLength} karakter{detail})");
            }

            return reasons.Count == 0 ? null : string.Join("; ", reasons) + ".";
        }

        /// <summary>Reddedilen isteği nedeniyle kaydeder; kayıt yazılamazsa siteye yine 401 döner.</summary>
        private async Task SaveRejectedEventAsync(ExtensionWebhookEvent webhookEvent, string reason)
        {
            webhookEvent.StatusCode = EventStatuses.Rejected;
            webhookEvent.ResultMessage = Truncate(ExtensionWebhookCodes.RejectedMessagePrefix + reason, ResultMessageMaxLength);
            try
            {
                await _eventRepository.AddAsync(webhookEvent);
                await _eventRepository.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Reddedilen eklenti bildirimi kaydedilemedi. CompanyExtensionId={CompanyExtensionId}", webhookEvent.CompanyExtensionId);
            }
        }

        /// <summary>Bildirimi o türü işleyen uygulamalara verir; biri hata verirse diğerleri yine alır.</summary>
        private async Task<DispatchOutcome> DispatchAsync(ExtensionWebhookEvent webhookEvent, ExtensionWebhookRequest request, CancellationToken cancellationToken)
        {
            var handlers = _handlers
                .Where(h => ExtensionCodeNormalizer.Normalize(h.ProviderCode) == webhookEvent.ProviderCode
                            && h.Resources.Contains(webhookEvent.Resource, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (handlers.Count == 0)
                return new DispatchOutcome(EventStatuses.Ignored, false, "Bu bildirimi işleyen uygulama yok; yalnız kaydedildi.");

            var context = new ExtensionWebhookContext(
                webhookEvent.Id,
                webhookEvent.CompanyId,
                webhookEvent.CompanyExtensionId,
                webhookEvent.ProviderCode,
                webhookEvent.Resource,
                request.Data,
                webhookEvent.Payload);

            var isHandled = false;
            var isFailed = false;
            var messages = new List<string>(handlers.Count);
            foreach (var handler in handlers)
            {
                try
                {
                    var result = await handler.HandleAsync(context, cancellationToken);
                    isHandled |= result.IsHandled;
                    messages.Add($"{handler.AppName}: {result.Message}");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    isFailed = true;
                    messages.Add($"{handler.AppName}: bildirim iletilemedi.");
                    _logger.LogError(ex,
                        "Eklenti bildirimi uygulamaya iletilemedi. App={App}, CompanyExtensionId={CompanyExtensionId}, Resource={Resource}",
                        handler.AppName, webhookEvent.CompanyExtensionId, webhookEvent.Resource);
                }
            }

            var status = isFailed ? EventStatuses.Failed : isHandled ? EventStatuses.Delivered : EventStatuses.Ignored;
            return new DispatchOutcome(status, isHandled, string.Join(" | ", messages));
        }

        /// <summary>Bağlantıyı okur ve kullanıcının o şirkete erişimini doğrular.</summary>
        private async Task<AccessibleExtension> GetAccessibleExtensionAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken)
        {
            var extension = await _companyExtensionRepository
                .GetWhere(c => c.Id == companyExtensionId, tracking: false)
                .Select(c => new { c.CompanyId, c.Extension.Name, c.Extension.Code })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyExtensionNotFound;

            await _companyAccess.EnsureCanAccessCompanyAsync(userId, extension.CompanyId, cancellationToken);
            return new AccessibleExtension(extension.CompanyId, extension.Name, ExtensionCodeNormalizer.Normalize(extension.Code));
        }

        /// <summary>
        /// Eski bildirim kayıtları en fazla saatte bir silinir (bildirim yoğunken her istekte değil). Parça parça silinir ve bir turda
        /// <see cref="CleanupMaxRowsPerRun"/>'dan fazlası silinmez: tek komutla yüz binlerce satır silmek günlük dosyasını büyütür ve
        /// bildirimin cevabını geciktirir; kalanı sonraki turda silinir.
        /// </summary>
        private async Task DeleteOldEventsAsync(CancellationToken cancellationToken)
        {
            var nowTicks = DateTime.UtcNow.Ticks;
            var lastTicks = Interlocked.Read(ref _lastCleanupTicks);
            if (nowTicks - lastTicks < CleanupInterval.Ticks
                || Interlocked.CompareExchange(ref _lastCleanupTicks, nowTicks, lastTicks) != lastTicks)
                return;

            var cutoff = DateTime.UtcNow.AddDays(-ExtensionWebhookCodes.RetentionDays);
            try
            {
                for (var deleted = 0; deleted < CleanupMaxRowsPerRun;)
                {
                    var affected = await _eventRepository
                        .GetWhere(e => e.CreatedDate < cutoff, tracking: false)
                        .Take(CleanupBatchSize)
                        .ExecuteDeleteAsync(cancellationToken);
                    deleted += affected;
                    if (affected < CleanupBatchSize)
                        break;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Eski eklenti bildirim kayıtları silinemedi.");
            }
        }

        private static bool IsSupported(string provider, string resource)
            => ExtensionWebhookCodes.SupportedResources.TryGetValue(provider, out var resources)
               && resources.Contains(resource, StringComparer.Ordinal);

        private static string[] ExternalIdFields(string resource)
            => ExtensionWebhookCodes.ExternalIdFields.TryGetValue(resource, out var fields) ? fields : [];

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }

        private static string TurkeyText(DateTime utc) => utc.AddHours(3).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

        /// <summary>Türkiye saatine göre bugünün başlangıcı (UTC). Türkiye 2016'dan beri yaz saati uygulamaz.</summary>
        private static DateTime TurkeyTodayStartUtc()
        {
            var offset = TimeSpan.FromHours(3);
            var turkeyNow = DateTime.UtcNow + offset;
            return DateTime.SpecifyKind(turkeyNow.Date - offset, DateTimeKind.Utc);
        }

        private sealed record DispatchOutcome(byte Status, bool IsHandled, string Message);

        private sealed record AccessibleExtension(Guid CompanyId, string Name, string ProviderCode);
    }
}
