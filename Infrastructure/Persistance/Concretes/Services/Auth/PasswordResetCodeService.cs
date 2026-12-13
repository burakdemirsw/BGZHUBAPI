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
    /// <inheritdoc cref="IPasswordResetCodeService" />
    public class PasswordResetCodeService : IPasswordResetCodeService
    {
        // Giriş kodundan (6 hane) uzundur: bu kodu istemek için şifre bilmek gerekmez, deneme yalnız adresle yapılabilir
        private const int CodeLength = 8;
        private const int CodeUpperBound = 100_000_000;

        private const int MaxAttemptsPerCode = 5;
        private const int MaxCodesPerHour = 5;
        private const int MaxCodesPerDay = 10;

        private const string SenderName = "BGZHUB";
        private const string Subject = "BGZHUB şifre sıfırlama kodu";

        private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(20);

        private readonly IUserPasswordResetCodeRepository _resetCodeRepository;
        private readonly IUserRepository _userRepository;
        private readonly IMailSettingService _mailSettingService;
        private readonly PasswordResetQueue _queue;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PasswordResetCodeService> _logger;

        public PasswordResetCodeService(
            IUserPasswordResetCodeRepository resetCodeRepository,
            IUserRepository userRepository,
            IMailSettingService mailSettingService,
            PasswordResetQueue queue,
            IConfiguration configuration,
            ILogger<PasswordResetCodeService> logger)
        {
            _resetCodeRepository = resetCodeRepository;
            _userRepository = userRepository;
            _mailSettingService = mailSettingService;
            _queue = queue;
            _configuration = configuration;
            _logger = logger;
        }

        /// <inheritdoc />
        public PasswordResetRequestedResponse Request(string email)
        {
            _queue.Enqueue(email.Trim());
            return new PasswordResetRequestedResponse((int)CodeLifetime.TotalSeconds, (int)ResendInterval.TotalSeconds);
        }

        /// <inheritdoc />
        public async Task SendAsync(string email, CancellationToken cancellationToken)
        {
            var normalizedEmail = email.ToLowerInvariant();
            var user = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail, tracking: false);
            if (user is null || user.IsBlocked)
                return;

            var now = DateTime.UtcNow;
            if (!await CanSendAsync(user.Id, now, cancellationToken))
                return;

            var code = RandomNumberGenerator.GetInt32(0, CodeUpperBound).ToString($"D{CodeLength}");
            var id = Guid.NewGuid();

            // Kod, mail gittikten sonra kaydedilir: gönderilemezse elindeki önceki kod geçerli kalır
            if (!await TrySendMailAsync(user.Email, code, cancellationToken))
                return;

            await RetireOldCodesAsync(user.Id, now);
            await _resetCodeRepository.AddAsync(new UserPasswordResetCode
            {
                Id = id,
                UserId = user.Id,
                CodeHash = HashCode(id, code),
                AttemptCount = 0,
                ExpireDate = now + CodeLifetime,
                CreatedDate = now,
                UpdatedDate = now
            });
            await _resetCodeRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task VerifyAsync(Guid userId, string? code)
        {
            var now = DateTime.UtcNow;
            var current = await _resetCodeRepository
                .GetWhere(c => c.UserId == userId && c.ConsumedDate == null && c.ExpireDate > now, tracking: false)
                .OrderByDescending(c => c.CreatedDate)
                .FirstOrDefaultAsync() ?? throw AppErrors.PasswordResetCodeInvalid;

            // Deneme, kod karşılaştırılmadan önce veritabanında sayılır: aynı anda gelen istekler sınırı aşamaz
            var counted = await _resetCodeRepository
                .GetWhere(c => c.Id == current.Id && c.ConsumedDate == null && c.AttemptCount < MaxAttemptsPerCode)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.AttemptCount, c => c.AttemptCount + 1)
                    .SetProperty(c => c.UpdatedDate, now));
            if (counted == 0)
                throw AppErrors.PasswordResetCodeInvalid;

            var expected = Encoding.ASCII.GetBytes(current.CodeHash);
            var actual = Encoding.ASCII.GetBytes(HashCode(current.Id, code?.Trim() ?? string.Empty));
            if (!CryptographicOperations.FixedTimeEquals(expected, actual))
                throw AppErrors.PasswordResetCodeInvalid;

            // Kod bir kez kullanılır: aynı anda gelen ikinci istek şifreyi değiştiremez
            var consumed = await _resetCodeRepository
                .GetWhere(c => c.Id == current.Id && c.ConsumedDate == null && c.ExpireDate > now)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.ConsumedDate, now)
                    .SetProperty(c => c.UpdatedDate, now));
            if (consumed == 0)
                throw AppErrors.PasswordResetCodeInvalid;
        }

        /// <summary>Adresini bilen biri kullanıcıya mail yağdıramaz, yeni kod isteyerek deneme hakkını sınırsız yenileyemez.</summary>
        private async Task<bool> CanSendAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
        {
            var dayAgo = now.AddDays(-1);
            var sentDates = await _resetCodeRepository
                .GetWhere(c => c.UserId == userId && c.CreatedDate > dayAgo, tracking: false)
                .Select(c => c.CreatedDate)
                .ToListAsync(cancellationToken);

            return sentDates.Count < MaxCodesPerDay
                && sentDates.Count(date => date > now.AddHours(-1)) < MaxCodesPerHour
                && !sentDates.Any(date => date > now - ResendInterval);
        }

        /// <summary>Kullanıcının bekleyen kodlarını geçersiz kılar, bir günden eskileri siler.</summary>
        private async Task RetireOldCodesAsync(Guid userId, DateTime now)
        {
            var obsolete = now.AddDays(-1);
            await _resetCodeRepository
                .GetWhere(c => c.UserId == userId && c.CreatedDate < obsolete)
                .ExecuteDeleteAsync();

            await _resetCodeRepository
                .GetWhere(c => c.UserId == userId && c.ConsumedDate == null && c.ExpireDate > now)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(c => c.ExpireDate, now)
                    .SetProperty(c => c.UpdatedDate, now));
        }

        private async Task<bool> TrySendMailAsync(string email, string code, CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(SendTimeout);
            try
            {
                // Alıcı adresi ve kod loga yazılmaz.
                var result = await _mailSettingService.SendFromDefaultAsync(
                    new OutgoingMail(email, Subject, ComposeBody(code), SenderName), timeout.Token);
                if (!result.IsSent)
                    _logger.LogWarning("Şifre sıfırlama maili gönderilemedi: {Message}", result.Message);

                return result.IsSent;
            }
            catch (Exception ex) when (ex is OperationCanceledException or SmtpException or FormatException or ArgumentException or InvalidOperationException)
            {
                _logger.LogWarning(ex, "Şifre sıfırlama maili gönderilemedi.");
                return false;
            }
        }

        // Mail programları sayfa stilini okumadığı için biçim satır içidir
        private static string ComposeBody(string code)
            => "<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#2b2f33;max-width:480px;\">"
             + "<h2 style=\"font-size:18px;margin:0 0 12px;\">Şifre sıfırlama kodunuz</h2>"
             + "<p style=\"margin:0 0 12px;\">BGZHUB şifrenizi yenilemek için aşağıdaki kodu yeni şifre ekranına yazın:</p>"
             + $"<p style=\"margin:0 0 12px;font-size:28px;font-weight:700;letter-spacing:6px;color:#0b6bcb;\">{code}</p>"
             + $"<p style=\"margin:0 0 12px;\">Kod {(int)CodeLifetime.TotalMinutes} dakika geçerlidir ve bir kez kullanılır. Kodu kimseyle paylaşmayın.</p>"
             + "<p style=\"margin:16px 0 0;color:#6b7280;font-size:12px;\">Bu isteği siz yapmadıysanız bu maili dikkate almayın; şifreniz değişmez.</p></div>";

        private string HashCode(Guid id, string code)
        {
            var key = _configuration["Token:SecurityKey"]
                ?? throw new InvalidOperationException("Token:SecurityKey tanımlı değil.");
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes($"password-reset:{id:N}:{code}")));
        }
    }
}
