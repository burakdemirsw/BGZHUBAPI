#nullable enable
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.PushNotification;
using Application.Helpers;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    /// <remarks>
    /// Destek Alanı'ndaki karşılığından farkı: BGZHUB'da oturum tablosu yoktur, cihaz kullanıcıya bağlanır. Başka
    /// kullanıcı aynı cihazda bildirim açınca önceki kayıt silinir; client çıkışta cihazı kapatır.
    /// </remarks>
    public sealed class PushNotificationService : IPushNotificationService
    {
        public const string HttpClientName = "WebPush";

        // Bildirim cihaza bu süre içinde iletilemezse (telefon kapalı) düşer
        private const string TimeToLiveSeconds = "86400";

        // Anahtar tek kayıttır: aynı anda iki istek oluşturmaya kalkarsa ikincisi birincil anahtara takılır
        private static readonly Guid ServerKeyId = new("8d3c2f6a-4b1e-4f7a-9c2d-5e6f7a8b9c01");
        private static readonly TimeSpan AuthorizationLifetime = TimeSpan.FromHours(12);

        private readonly IPushSubscriptionRepository _subscriptionRepository;
        private readonly IPushServerKeyRepository _serverKeyRepository;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ClientAppSettings _clientAppSettings;
        private readonly ILogger<PushNotificationService> _logger;

        public PushNotificationService(
            IPushSubscriptionRepository subscriptionRepository,
            IPushServerKeyRepository serverKeyRepository,
            IHttpClientFactory httpClientFactory,
            IOptions<ClientAppSettings> clientAppSettings,
            ILogger<PushNotificationService> logger)
        {
            _subscriptionRepository = subscriptionRepository;
            _serverKeyRepository = serverKeyRepository;
            _httpClientFactory = httpClientFactory;
            _clientAppSettings = clientAppSettings.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<PushPublicKeyResponse> GetPublicKeyAsync() => new((await GetServerKeyAsync()).PublicKey);

        /// <inheritdoc />
        public async Task SaveAsync(Guid userId, SavePushSubscriptionRequest request)
        {
            if (!WebPushPolicy.IsAllowedEndpoint(request.Endpoint) || !WebPushCrypto.AreValidDeviceKeys(request.P256dh, request.Auth))
                throw AppErrors.PushSubscriptionInvalid;

            var hash = HashEndpoint(request.Endpoint);
            var isCurrent = await _subscriptionRepository
                .GetWhere(s => s.EndpointHash == hash && s.UserId == userId && s.P256dh == request.P256dh && s.Auth == request.Auth, tracking: false)
                .AnyAsync();
            if (isCurrent)
                return;

            // Cihazda daha önce başka bir kullanıcı bildirim açmış olabilir: cihaz tek kayıttır, eskisi silinir
            await _subscriptionRepository.GetWhere(s => s.EndpointHash == hash, tracking: false).ExecuteDeleteAsync();

            var now = DateTime.UtcNow;
            await _subscriptionRepository.AddAsync(new PushSubscription
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Endpoint = request.Endpoint,
                EndpointHash = hash,
                P256dh = request.P256dh,
                Auth = request.Auth,
                CreatedDate = now,
                UpdatedDate = now
            });
            await _subscriptionRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task RemoveAsync(Guid userId, string? endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
                return;

            var hash = HashEndpoint(endpoint);
            await _subscriptionRepository
                .GetWhere(s => s.EndpointHash == hash && s.UserId == userId, tracking: false)
                .ExecuteDeleteAsync();
        }

        /// <inheritdoc />
        public async Task RemoveAllAsync(Guid userId) =>
            await _subscriptionRepository.GetWhere(s => s.UserId == userId, tracking: false).ExecuteDeleteAsync();

        /// <inheritdoc />
        public async Task<PushTestResponse> SendTestAsync(Guid userId, string? endpoint)
        {
            var hash = HashEndpoint(endpoint ?? string.Empty);
            var device = await _subscriptionRepository
                .GetWhere(s => s.EndpointHash == hash && s.UserId == userId, tracking: false)
                .FirstOrDefaultAsync() ?? throw AppErrors.PushSubscriptionNotFound;

            var payload = BuildPayload("Bildirimler açık", "Seçtiğiniz bildirimler bu cihaza böyle gelecek.", "/users/profile", "push-test");
            return new PushTestResponse(await SendAsync(device, payload, topic: null, await GetServerKeyAsync(), CancellationToken.None));
        }

        /// <inheritdoc />
        public async Task DeliverAsync(PushJob job, CancellationToken cancellationToken)
        {
            var userIds = job.UserIds.Distinct().ToList();
            if (userIds.Count == 0)
                return;

            var devices = await _subscriptionRepository
                .GetWhere(s => userIds.Contains(s.UserId) && !s.User.IsBlocked, tracking: false)
                .ToListAsync(cancellationToken);
            if (devices.Count == 0)
                return;

            var serverKey = await GetServerKeyAsync();
            var payload = BuildPayload(job.Title, job.Body, job.Url, job.Tag);
            foreach (var device in devices)
                await SendAsync(device, payload, job.Tag, serverKey, cancellationToken);
        }

        /// <summary>Bildirimi servise iletir; cihaz artık geçerli değilse (404 / 410) kaydı silinir.</summary>
        private async Task<bool> SendAsync(PushSubscription device, byte[] payload, string? topic, PushServerKey serverKey,
            CancellationToken cancellationToken)
        {
            // Adres kişiye özeldir, loga yalnız servisin adı yazılır
            var host = new Uri(device.Endpoint).Host;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, device.Endpoint);
                request.Content = new ByteArrayContent(WebPushCrypto.Encrypt(payload, device.P256dh, device.Auth));
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                request.Content.Headers.ContentEncoding.Add("aes128gcm");
                request.Headers.TryAddWithoutValidation("Authorization", WebPushCrypto.CreateAuthorization(
                    device.Endpoint, _clientAppSettings.ProductionBaseUrl, serverKey.PublicKey, serverKey.PrivateKey,
                    DateTimeOffset.UtcNow + AuthorizationLifetime));
                request.Headers.Add("TTL", TimeToLiveSeconds);
                request.Headers.Add("Urgency", "high");
                if (ToTopic(topic) is { } topicHeader)
                    request.Headers.Add("Topic", topicHeader);

                using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                    return true;

                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    await _subscriptionRepository.GetWhere(s => s.Id == device.Id, tracking: false)
                        .ExecuteDeleteAsync(cancellationToken);
                    return false;
                }

                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Telefon bildirimi reddedildi ({Host}, {Status}): {Detail}", host, (int)response.StatusCode,
                    Truncate(detail, 300));
                return false;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Telefon bildirimi gönderilemedi ({Host}).", host);
                return false;
            }
        }

        private async Task<PushServerKey> GetServerKeyAsync()
        {
            var existing = await FindServerKeyAsync();
            if (existing is not null)
                return existing;

            var (publicKey, privateKey) = WebPushCrypto.CreateKeys();
            var now = DateTime.UtcNow;
            var created = new PushServerKey
            {
                Id = ServerKeyId,
                PublicKey = publicKey,
                PrivateKey = privateKey,
                CreatedDate = now,
                UpdatedDate = now
            };
            await _serverKeyRepository.AddAsync(created);
            try
            {
                await _serverKeyRepository.SaveChangesAsync();
                return created;
            }
            catch (DbUpdateException)
            {
                _serverKeyRepository.Remove(created);
                return await FindServerKeyAsync() ?? throw new InvalidOperationException("Bildirim anahtarı oluşturulamadı.");
            }
        }

        private async Task<PushServerKey?> FindServerKeyAsync() =>
            await _serverKeyRepository.GetWhere(k => k.Id == ServerKeyId, tracking: false).FirstOrDefaultAsync();

        /// <summary>Client'taki <c>public/push-sw.js</c> bu alanları okur; birlikte değişir.</summary>
        private static byte[] BuildPayload(string title, string? body, string url, string? tag) =>
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                title = Truncate(title, WebPushPolicy.TitleMaxLength),
                body = Truncate(body ?? string.Empty, WebPushPolicy.BodyMaxLength),
                url = url.StartsWith('/') ? url : "/" + url,
                tag
            });

        /// <summary>
        /// Servis, cihaza iletilmemiş aynı konulu bildirimi yenisiyle değiştirir. Konu en çok 32 karakter ve URL-güvenli
        /// base64 olmalıdır; etiketten özetle üretilir.
        /// </summary>
        private static string? ToTopic(string? tag) =>
            string.IsNullOrWhiteSpace(tag)
                ? null
                : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tag)))[..32].ToLowerInvariant();

        private static string Truncate(string value, int maxLength) =>
            value.Length > maxLength ? value[..(maxLength - 1)] + "…" : value;

        private static string HashEndpoint(string endpoint) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
    }
}
