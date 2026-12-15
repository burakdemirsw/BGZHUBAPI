#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Auth;
using Application.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class UserSessionService(
        AIMessageDbContext context,
        IMemoryCache cache,
        IConfiguration configuration,
        IUserSessionNotifier notifier,
        ILogger<UserSessionService> logger) : IUserSessionService
    {
        private const int MissingTableError = 208;

        /// <summary>Kullanıcının hiçbir oturumu geçerli değil (bkz. <see cref="Domain.Entities.UserSession.SessionId"/>).</summary>
        private static readonly Guid AllClosed = Guid.Empty;

        // Her istekte veritabanına gidilmesin diye; giriş aynı süreçte olduğu için önbellek zaten hemen silinir
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

        // Yazılmamışsa kapalıdır: kural hazırdır ama ancak sunucu ayarıyla açılır
        private readonly bool _isEnabled = configuration.GetValue("Token:SingleSession", false);

        /// <inheritdoc />
        public async Task StartAsync(Guid userId, Guid sessionId)
        {
            if (_isEnabled && await TryReplaceAsync(userId, sessionId))
                await notifier.NotifyStartedAsync(userId, sessionId);
        }

        /// <inheritdoc />
        // Kayıt kurala bağlı değildir: yerelde değişen şifre ortak veritabanındadır, kuralın açık olduğu yerde oturumlar kapanmalı
        public async Task CloseAllAsync(Guid userId)
        {
            if (await TryReplaceAsync(userId, AllClosed) && _isEnabled)
                await notifier.NotifyAllClosedAsync(userId);
        }

        /// <inheritdoc />
        public Task<Guid?> GetActiveIdAsync(Guid userId) =>
            context.UserSessions.AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => (Guid?)s.SessionId)
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public async Task<UserSessionState> GetStateAsync(Guid userId, Guid? sessionId)
        {
            if (!_isEnabled)
                return UserSessionState.Active;

            // Önbellek yalnız "geçerli" demek için kullanılır: eski kalmış değer yeni giren cihazı dışarı atmasın
            if (cache.TryGetValue(CacheKey(userId), out Guid? cachedId) && cachedId == sessionId)
                return UserSessionState.Active;

            try
            {
                var activeId = await GetActiveIdAsync(userId);
                if (activeId == AllClosed)
                    return UserSessionState.Closed;

                cache.Set(CacheKey(userId), activeId, CacheDuration);
                return activeId == sessionId ? UserSessionState.Active : UserSessionState.Replaced;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Kullanıcının geçerli oturumu okunamadı, istek engellenmedi: {UserId}", userId);
                return UserSessionState.Active;
            }
        }

        /// <summary>Geçerli oturumu değiştirir; tablo kurulamadıysa false döner.</summary>
        private async Task<bool> TryReplaceAsync(Guid userId, Guid sessionId)
        {
            try
            {
                await SaveAsync(userId, sessionId);
            }
            catch (SqlException ex) when (ex.Number == MissingTableError)
            {
                // Giriş ve şifre değiştirme çalışmaya devam etsin; kural tablo kurulunca başlar
                logger.LogError(ex, "Oturum tablosu yok, önceki oturumlar kapatılamadı. AddUserSessions.sql çalıştırılmalı.");
                return false;
            }

            cache.Remove(CacheKey(userId));
            return true;
        }

        private async Task SaveAsync(Guid userId, Guid sessionId)
        {
            var now = DateTime.UtcNow;
            var insertedCount = await context.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.UserSessions (UserId, SessionId, StartedDate)
                SELECT {userId}, {sessionId}, {now}
                WHERE NOT EXISTS (SELECT 1 FROM dbo.UserSessions WITH (UPDLOCK, HOLDLOCK) WHERE UserId = {userId})
                """);
            if (insertedCount > 0)
                return;

            await context.UserSessions
                .Where(s => s.UserId == userId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.SessionId, sessionId)
                    .SetProperty(x => x.StartedDate, now));
        }

        private static string CacheKey(Guid userId) => $"auth:active-session:{userId}";
    }
}
