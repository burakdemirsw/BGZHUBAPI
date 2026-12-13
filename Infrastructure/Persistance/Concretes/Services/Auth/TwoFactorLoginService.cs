#nullable enable

using System;
using System.Linq;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Auth;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc cref="ITwoFactorLoginService" />
    public class TwoFactorLoginService : ITwoFactorLoginService
    {
        private const int CodeLength = 6;
        private const int MaxAttemptsPerCode = 5;

        /// <summary>
        /// Kullanıcının bir saatteki toplam hatalı deneme sınırı: yeni kod isteyerek deneme hakkı sınırsız yenilenemez.
        /// </summary>
        private const int MaxFailedAttemptsPerHour = 15;

        private const string SenderName = "BGZHUB";
        private const string Subject = "BGZHUB giriş doğrulama kodu";

        private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(20);

        private readonly IUserLoginCodeRepository _loginCodeRepository;
        private readonly IUserRepository _userRepository;
        private readonly ICompanySettingService _companySettingService;
        private readonly IMailSettingService _mailSettingService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<TwoFactorLoginService> _logger;

        public TwoFactorLoginService(
            IUserLoginCodeRepository loginCodeRepository,
            IUserRepository userRepository,
            ICompanySettingService companySettingService,
            IMailSettingService mailSettingService,
            IConfiguration configuration,
            ILogger<TwoFactorLoginService> logger)
        {
            _loginCodeRepository = loginCodeRepository;
            _userRepository = userRepository;
            _companySettingService = companySettingService;
            _mailSettingService = mailSettingService;
            _configuration = configuration;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<bool> IsRequiredAsync(User user)
        {
            if (user.CompanyId is not { } companyId || companyId == Guid.Empty)
                return false;

            var settings = await _companySettingService.GetValuesAsync(companyId);
            return settings.GetBool(CompanySettingKeys.TwoFactorAuthEnabled);
        }

        /// <inheritdoc />
        public async Task<TwoFactorChallengeResponse> StartAsync(User user)
        {
            var now = DateTime.UtcNow;
            var recentThreshold = now - ResendInterval;

            // Giriş düğmesine arka arkaya basılınca her seferinde yeni mail gitmesin
            var recent = await _loginCodeRepository
                .GetWhere(c => c.UserId == user.Id && c.ConsumedDate == null && c.ExpireDate > now && c.CreatedDate > recentThreshold, tracking: false)
                .OrderByDescending(c => c.CreatedDate)
                .FirstOrDefaultAsync();

            return recent is null ? await SendNewCodeAsync(user, now) : MapToResponse(recent, user.Email, now);
        }

        /// <inheritdoc />
        public async Task<TwoFactorChallengeResponse> ResendAsync(Guid challengeId)
        {
            var now = DateTime.UtcNow;
            var current = await FindPendingAsync(challengeId, now);

            if (current.CreatedDate > now - ResendInterval)
                throw AppErrors.TwoFactorTooFrequent;

            var user = await _userRepository.GetSingleAsync(u => u.Id == current.UserId, tracking: false);
            if (user is null)
                throw AppErrors.TwoFactorExpired;
            if (user.IsBlocked)
                throw AppErrors.UserBlocked;

            return await SendNewCodeAsync(user, now);
        }

        /// <inheritdoc />
        public async Task<Guid> VerifyAsync(Guid challengeId, string? code)
        {
            var now = DateTime.UtcNow;
            var current = await FindPendingAsync(challengeId, now);

            // Deneme, kod karşılaştırılmadan önce veritabanında sayılır: aynı anda gelen istekler sınırı aşamaz
            var counted = await _loginCodeRepository
                .GetWhere(c => c.Id == challengeId && c.ConsumedDate == null && c.AttemptCount < MaxAttemptsPerCode)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.AttemptCount, c => c.AttemptCount + 1)
                    .SetProperty(c => c.UpdatedDate, now));
            if (counted == 0)
                throw AppErrors.TwoFactorAttemptsExceeded;

            var expected = Encoding.ASCII.GetBytes(current.CodeHash);
            var actual = Encoding.ASCII.GetBytes(HashCode(challengeId, code?.Trim() ?? string.Empty));
            if (!CryptographicOperations.FixedTimeEquals(expected, actual))
                throw AppErrors.TwoFactorCodeInvalid;

            // Kod bir kez kullanılır: aynı anda gelen ikinci istek oturum açamaz
            var consumed = await _loginCodeRepository
                .GetWhere(c => c.Id == challengeId && c.ConsumedDate == null && c.ExpireDate > now)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.ConsumedDate, now)
                    .SetProperty(c => c.UpdatedDate, now));
            if (consumed == 0)
                throw AppErrors.TwoFactorExpired;

            return current.UserId;
        }

        private async Task<UserLoginCode> FindPendingAsync(Guid challengeId, DateTime now)
            => await _loginCodeRepository
                .GetWhere(c => c.Id == challengeId && c.ConsumedDate == null && c.ExpireDate > now, tracking: false)
                .FirstOrDefaultAsync() ?? throw AppErrors.TwoFactorExpired;

        private async Task<TwoFactorChallengeResponse> SendNewCodeAsync(User user, DateTime now)
        {
            await EnsureNotLockedAsync(user.Id, now);

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString($"D{CodeLength}");
            var id = Guid.NewGuid();
            var entity = new UserLoginCode
            {
                Id = id,
                UserId = user.Id,
                CodeHash = HashCode(id, code),
                AttemptCount = 0,
                ExpireDate = now + CodeLifetime,
                CreatedDate = now,
                UpdatedDate = now
            };

            // Kod, mail gittikten sonra kaydedilir: gönderilemezse kullanıcı beklemeden yeniden deneyebilir ve elindeki
            // önceki kod geçerli kalır
            if (!await TrySendAsync(user.Email, code))
                throw AppErrors.TwoFactorMailFailed;

            await RetireOldCodesAsync(user.Id, now);
            await _loginCodeRepository.AddAsync(entity);
            await _loginCodeRepository.SaveChangesAsync();

            return MapToResponse(entity, user.Email, now);
        }

        private async Task EnsureNotLockedAsync(Guid userId, DateTime now)
        {
            var since = now.AddHours(-1);
            var failedAttempts = await _loginCodeRepository
                .GetWhere(c => c.UserId == userId && c.ConsumedDate == null && c.CreatedDate > since, tracking: false)
                .SumAsync(c => c.AttemptCount);

            if (failedAttempts >= MaxFailedAttemptsPerHour)
                throw AppErrors.TwoFactorLocked;
        }

        /// <summary>Kullanıcının bekleyen kodlarını geçersiz kılar, bir günden eskileri siler.</summary>
        private async Task RetireOldCodesAsync(Guid userId, DateTime now)
        {
            var obsolete = now.AddDays(-1);
            await _loginCodeRepository
                .GetWhere(c => c.UserId == userId && c.CreatedDate < obsolete)
                .ExecuteDeleteAsync();

            await _loginCodeRepository
                .GetWhere(c => c.UserId == userId && c.ConsumedDate == null && c.ExpireDate > now)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.ExpireDate, now)
                    .SetProperty(c => c.UpdatedDate, now));
        }

        private async Task<bool> TrySendAsync(string email, string code)
        {
            using var timeout = new CancellationTokenSource(SendTimeout);
            try
            {
                // Alıcı adresi ve kod loga yazılmaz.
                var result = await _mailSettingService.SendFromDefaultAsync(
                    new OutgoingMail(email, Subject, ComposeBody(code), SenderName), timeout.Token);
                if (!result.IsSent)
                    _logger.LogWarning("Giriş kodu maili gönderilemedi: {Message}", result.Message);

                return result.IsSent;
            }
            catch (Exception ex) when (ex is OperationCanceledException or SmtpException or FormatException or ArgumentException or InvalidOperationException)
            {
                _logger.LogWarning(ex, "Giriş kodu maili gönderilemedi.");
                return false;
            }
        }

        // Mail programları sayfa stilini okumadığı için biçim satır içidir
        private static string ComposeBody(string code)
            => "<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#2b2f33;max-width:480px;\">"
             + "<h2 style=\"font-size:18px;margin:0 0 12px;\">Giriş doğrulama kodunuz</h2>"
             + "<p style=\"margin:0 0 12px;\">BGZHUB'a girişi tamamlamak için aşağıdaki kodu giriş ekranına yazın:</p>"
             + $"<p style=\"margin:0 0 12px;font-size:28px;font-weight:700;letter-spacing:6px;color:#0b6bcb;\">{code}</p>"
             + $"<p style=\"margin:0 0 12px;\">Kod {(int)CodeLifetime.TotalMinutes} dakika geçerlidir ve bir kez kullanılır. Kodu kimseyle paylaşmayın.</p>"
             + "<p style=\"margin:16px 0 0;color:#6b7280;font-size:12px;\">Giriş yapmaya çalışan siz değilseniz şifreniz başkasının eline geçmiş olabilir; şifrenizi değiştirin.</p></div>";

        private string HashCode(Guid challengeId, string code)
        {
            var key = _configuration["Token:SecurityKey"]
                ?? throw new InvalidOperationException("Token:SecurityKey tanımlı değil.");
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{challengeId:N}:{code}")));
        }

        private static TwoFactorChallengeResponse MapToResponse(UserLoginCode entity, string email, DateTime now)
            => new(
                entity.Id,
                MaskEmail(email),
                SecondsUntil(entity.ExpireDate, now),
                SecondsUntil(entity.CreatedDate + ResendInterval, now));

        private static int SecondsUntil(DateTime date, DateTime now) => Math.Max(0, (int)Math.Ceiling((date - now).TotalSeconds));

        private static string MaskEmail(string email)
        {
            var at = email.LastIndexOf('@');
            return at < 1 ? "***" : $"{email[0]}***{email[at..]}";
        }
    }
}
