#nullable enable

using System;
using Application.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc cref="ILoginAttemptGuard" />
    /// <remarks>
    /// Sayaç sunucunun belleğindedir (API yeniden başlayınca sıfırlanır). Bekleme sürerken gelen deneme şifreye bakılmadan
    /// reddedilir ve sayılmaz; bekleme bitince her yanlış deneme bir sonraki, daha uzun beklemeyi başlatır.
    /// </remarks>
    public sealed class LoginAttemptGuard : ILoginAttemptGuard
    {
        /// <summary>Bekleme bu sıradaki yanlış denemede başlar (öncekiler beklemesizdir).</summary>
        private const int FirstWaitAt = 5;

        /// <summary>5. yanlış denemede 1 dk, 6.'da 5 dk, 7.'de 15 dk, sonrakilerin her birinde 30 dk.</summary>
        private static readonly TimeSpan[] Waits =
        [
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15),
            TimeSpan.FromMinutes(30),
        ];

        /// <summary>Son yanlış denemeden bu kadar sonra sayaç kendiliğinden sıfırlanır.</summary>
        private static readonly TimeSpan CounterLifetime = TimeSpan.FromHours(24);

        private readonly IMemoryCache _cache;

        // Okuma + yazma tek adım olsun: aynı anda gelen yanlış denemeler sayaçtan kaçmasın
        private readonly object _sync = new();

        public LoginAttemptGuard(IMemoryCache cache) => _cache = cache;

        /// <inheritdoc />
        public TimeSpan GetRemainingWait(string email)
        {
            lock (_sync)
            {
                if (!_cache.TryGetValue(Key(email), out Entry? entry) || entry is null)
                    return TimeSpan.Zero;

                var remaining = entry.WaitUntilUtc - DateTime.UtcNow;
                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }
        }

        /// <inheritdoc />
        public LoginFailure RegisterFailure(string email)
        {
            lock (_sync)
            {
                var key = Key(email);
                var failures = (_cache.TryGetValue(key, out Entry? entry) && entry is not null ? entry.Failures : 0) + 1;
                var wait = failures < FirstWaitAt
                    ? TimeSpan.Zero
                    : Waits[Math.Min(failures - FirstWaitAt, Waits.Length - 1)];

                _cache.Set(key, new Entry(failures, DateTime.UtcNow + wait), CounterLifetime);
                return new LoginFailure(Math.Max(FirstWaitAt - failures, 0), wait, failures == FirstWaitAt);
            }
        }

        /// <inheritdoc />
        public void Reset(string email)
        {
            lock (_sync)
                _cache.Remove(Key(email));
        }

        private static string Key(string email) => $"login-failures:{email.Trim().ToLowerInvariant()}";

        private sealed record Entry(int Failures, DateTime WaitUntilUtc);
    }
}
