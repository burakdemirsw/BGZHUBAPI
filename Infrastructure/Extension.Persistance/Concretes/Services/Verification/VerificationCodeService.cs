using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Extension.Application.DTOs.Verification;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Verification
{
    /// <summary>
    /// Müşteri doğrulama kodlarını üretir ve doğrular. SMS gönderimi (NetGsm) çağıran tarafındadır:
    /// önce <see cref="CreateAsync"/> ile kayıt açılır, SMS iletilince <see cref="ActivateAsync"/> çağrılır.
    /// Aynı belge için birden çok kod istenebilir; kodlar iptal edilmez, süresi (ExpireDate) dolunca düşer.
    /// </summary>
    public class VerificationCodeService : IVerificationCodeService
    {
        /// <summary>Şirket ayarı tanımlı değilse kullanılacak geçerlilik süresi (saniye).</summary>
        private const int DefaultLifetimeSeconds = 120;

        /// <summary>Şirket ayarı tanımlı değilse aynı belge için iki kod isteği arasındaki en az süre (saniye).</summary>
        private const int DefaultResendIntervalSeconds = 60;

        /// <summary>
        /// Aynı belge için bir saatte üretilebilecek en çok kod. Kod herkese açık uçtan istenir ve siparişin telefonuna SMS
        /// gider; aralık sınırı (<see cref="DefaultResendIntervalSeconds"/>) tek başına saatte 60 SMS'e izin verirdi.
        /// </summary>
        private const int HourlyCodeLimit = 5;

        /// <summary>Kod aralığı 000000-999999; geçerli kodlarla çakışırsa bu kadar kez yeniden denenir.</summary>
        private const int KeyGenerationAttemptLimit = 10;

        private readonly IVerificationCodeRepository _verificationCodeRepository;
        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanySettingService _companySettingService;

        public VerificationCodeService(
            IVerificationCodeRepository verificationCodeRepository,
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanySettingService companySettingService)
        {
            _verificationCodeRepository = verificationCodeRepository;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companySettingService = companySettingService;
        }

        /// <summary>
        /// Belge için 6 haneli yeni kod üretir ve <c>IsActive = false</c> ile kaydeder.
        /// Geçerlilik süresi şirket ayarından (<c>verification_code_lifetime_seconds</c>), aynı belge için
        /// iki istek arasındaki en az süre <c>verification_code_resend_interval_seconds</c>'ten okunur.
        /// </summary>
        public async Task<VerificationCodeResponse> CreateAsync(CreateVerificationCodeRequest request)
        {
            var referenceNumber = NormalizeReference(request.ReferenceNumber);

            var now = DateTime.UtcNow;
            var settings = await _companySettingService.GetValuesAsync(request.CompanyId);

            await EnsureResendIntervalPassedAsync(request, referenceNumber, settings, now);
            await EnsureHourlyLimitNotReachedAsync(request, referenceNumber, now);

            var entity = new VerificationCode
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionId = request.ExtensionId,
                ReferenceNumber = referenceNumber,
                ExtensionCode = await ResolveExtensionCodeAsync(request.ExtensionId),
                Key = await GenerateUniqueKeyAsync(request.CompanyId, request.ExtensionId, now),
                IsActive = false,
                ExpireDate = now.AddSeconds(ResolveLifetimeSeconds(settings)),
                CreatedDate = now,
                UpdatedDate = now
            };

            await _verificationCodeRepository.AddAsync(entity);
            await _verificationCodeRepository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        /// <summary>
        /// SMS iletildikten sonra kodu doğrulanmayı bekler duruma alır. Zaten aktifse kayıt değişmez.
        /// </summary>
        public async Task<VerificationCodeResponse> ActivateAsync(Guid id)
        {
            var entity = await _verificationCodeRepository.GetByIdAsync(id)
                ?? throw AppErrors.VerificationCodeNotFound;

            if (entity.ExpireDate <= DateTime.UtcNow)
                throw AppErrors.VerificationCodeExpired;

            if (!entity.IsActive)
            {
                entity.IsActive = true;
                entity.UpdatedDate = DateTime.UtcNow;

                _verificationCodeRepository.Update(entity);
                await _verificationCodeRepository.SaveChangesAsync();
            }

            return MapToResponse(entity);
        }

        /// <summary>
        /// Müşterinin girdiği kodu doğrular ve kaydı tüketir (<c>IsActive = false</c>).
        /// Süresi dolmuş kod, kod doğru olsa bile kabul edilmez.
        /// </summary>
        public async Task<VerificationCodeResponse> VerifyAsync(VerifyVerificationCodeRequest request)
        {
            var referenceNumber = NormalizeReference(request.ReferenceNumber);

            var key = request.Key?.Trim();
            if (string.IsNullOrWhiteSpace(key))
                throw AppErrors.VerificationCodeInvalid;

            var matches = await _verificationCodeRepository
                .GetWhere(x => x.CompanyId == request.CompanyId
                            && x.ExtensionId == request.ExtensionId
                            && x.ReferenceNumber == referenceNumber
                            && x.Key == key
                            && x.IsActive)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();

            if (matches.Count == 0)
                throw AppErrors.VerificationCodeInvalid;

            // Kod doğru ama süresi geçmişse kullanıcıya "yeni kod iste" demek için ayrı hata döner.
            var entity = matches.FirstOrDefault(x => x.ExpireDate > DateTime.UtcNow)
                ?? throw AppErrors.VerificationCodeExpired;

            entity.IsActive = false;
            entity.UpdatedDate = DateTime.UtcNow;

            _verificationCodeRepository.Update(entity);
            await _verificationCodeRepository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        /// <summary>Kaydı Id ile getirir.</summary>
        public async Task<VerificationCodeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _verificationCodeRepository.GetByIdAsync(id)
                ?? throw AppErrors.VerificationCodeNotFound;

            return MapToResponse(entity);
        }

        /// <summary>Belgenin doğrulanmayı bekleyen, süresi dolmamış en yeni kodunu getirir.</summary>
        public async Task<VerificationCodeResponse?> GetActiveAsync(Guid companyId, Guid extensionId, string referenceNumber)
        {
            var normalized = NormalizeReference(referenceNumber);
            var now = DateTime.UtcNow;

            var entity = await _verificationCodeRepository
                .GetWhere(x => x.CompanyId == companyId
                            && x.ExtensionId == extensionId
                            && x.ReferenceNumber == normalized
                            && x.IsActive
                            && x.ExpireDate > now, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .FirstOrDefaultAsync();

            return entity is null ? null : MapToResponse(entity);
        }

        /// <summary>Şirketin doğrulama kodlarını filtreli ve sayfalı listeler.</summary>
        public async Task<PagedResult<VerificationCodeResponse>> GetPagedAsync(VerificationCodePagedRequest request)
        {
            var pagination = request.Pagination;
            var pageNumber = pagination.PageNumber < 1 ? 1 : pagination.PageNumber;
            var pageSize = pagination.PageSize is < 1 or > 200 ? 20 : pagination.PageSize;

            var query = _verificationCodeRepository
                .GetWhere(x => x.CompanyId == pagination.CompanyId, tracking: false);

            if (request.ExtensionId.HasValue)
                query = query.Where(x => x.ExtensionId == request.ExtensionId.Value);

            if (!string.IsNullOrWhiteSpace(request.ReferenceNumber))
            {
                var referenceNumber = request.ReferenceNumber.Trim();
                query = query.Where(x => x.ReferenceNumber == referenceNumber);
            }

            if (request.IsActive.HasValue)
                query = query.Where(x => x.IsActive == request.IsActive.Value);

            if (!string.IsNullOrWhiteSpace(pagination.SearchTerm))
            {
                var searchTerm = pagination.SearchTerm.Trim();
                query = query.Where(x => x.ReferenceNumber.Contains(searchTerm) || x.Key.Contains(searchTerm));
            }

            query = ApplySort(query, pagination.SortBy, pagination.SortDescending);

            var totalCount = await query.CountAsync();
            var entities = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var items = entities.Select(MapToResponse).ToList();

            return PagedResult<VerificationCodeResponse>.Create(items, pageNumber, pageSize, totalCount);
        }

        private static IQueryable<VerificationCode> ApplySort(
            IQueryable<VerificationCode> query,
            string? sortBy,
            bool sortDescending)
        {
            return (sortBy?.Trim().ToLowerInvariant()) switch
            {
                "referencenumber" => sortDescending ? query.OrderByDescending(x => x.ReferenceNumber) : query.OrderBy(x => x.ReferenceNumber),
                "key" => sortDescending ? query.OrderByDescending(x => x.Key) : query.OrderBy(x => x.Key),
                "isactive" => sortDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                "expiredate" => sortDescending ? query.OrderByDescending(x => x.ExpireDate) : query.OrderBy(x => x.ExpireDate),
                "updateddate" => sortDescending ? query.OrderByDescending(x => x.UpdatedDate) : query.OrderBy(x => x.UpdatedDate),
                "createddate" => sortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                // Sıralama verilmezse en yeni kayıt başa gelir.
                _ => query.OrderByDescending(x => x.CreatedDate)
            };
        }

        private static string NormalizeReference(string? referenceNumber)
        {
            var normalized = referenceNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                throw AppErrors.VerificationCodeReferenceRequired;

            return normalized;
        }

        /// <summary>
        /// Kod alanı Id'den çözülür; çağıran taraf iki alanı ayrı ayrı göndermez.
        /// </summary>
        private async Task<string> ResolveExtensionCodeAsync(Guid extensionId)
        {
            var code = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == extensionId, tracking: false)
                .Select(x => x.Code)
                .FirstOrDefaultAsync();

            return string.IsNullOrWhiteSpace(code) ? throw AppErrors.ExtensionDefinitionNotFound : code;
        }

        /// <summary>
        /// Geçerlilik süresi şirket ayarından okunur; tanım yoksa veya geçersizse 120 saniye kullanılır.
        /// </summary>
        private static int ResolveLifetimeSeconds(CompanySettingValues settings)
        {
            var lifetimeSeconds = settings.GetInt(CompanySettingKeys.VerificationCodeLifetimeSeconds, DefaultLifetimeSeconds);

            return lifetimeSeconds < 1 ? DefaultLifetimeSeconds : lifetimeSeconds;
        }

        /// <summary>
        /// Aynı belge (sipariş) için kısa aralıkla ikinci kod istenmesini engeller: son kod isteğinden
        /// beri şirket ayarındaki süre (<c>verification_code_resend_interval_seconds</c>, varsayılan 60 sn)
        /// geçmediyse <c>AppErrors.VerificationCodeTooFrequent</c> fırlatılır. Ayar 0 ise kontrol kapanır.
        /// </summary>
        private async Task EnsureResendIntervalPassedAsync(
            CreateVerificationCodeRequest request,
            string referenceNumber,
            CompanySettingValues settings,
            DateTime now)
        {
            var intervalSeconds = settings.GetInt(
                CompanySettingKeys.VerificationCodeResendIntervalSeconds,
                DefaultResendIntervalSeconds);

            if (intervalSeconds < 1)
                return;

            var threshold = now.AddSeconds(-intervalSeconds);

            var hasRecentCode = await _verificationCodeRepository
                .GetWhere(x => x.CompanyId == request.CompanyId
                            && x.ExtensionId == request.ExtensionId
                            && x.ReferenceNumber == referenceNumber
                            && x.CreatedDate > threshold, tracking: false)
                .AnyAsync();

            if (hasRecentCode)
                throw AppErrors.VerificationCodeTooFrequent;
        }

        /// <summary>
        /// Aynı belge için son bir saatte <see cref="HourlyCodeLimit"/> kod üretildiyse
        /// <c>AppErrors.VerificationCodeHourlyLimit</c> fırlatır (şirket ayarından bağımsız).
        /// </summary>
        private async Task EnsureHourlyLimitNotReachedAsync(
            CreateVerificationCodeRequest request,
            string referenceNumber,
            DateTime now)
        {
            var threshold = now.AddHours(-1);

            var codesInLastHour = await _verificationCodeRepository
                .GetWhere(x => x.CompanyId == request.CompanyId
                            && x.ExtensionId == request.ExtensionId
                            && x.ReferenceNumber == referenceNumber
                            && x.CreatedDate > threshold, tracking: false)
                .CountAsync();

            if (codesInLastHour >= HourlyCodeLimit)
                throw AppErrors.VerificationCodeHourlyLimit;
        }

        /// <summary>
        /// Şirket + sağlayıcı içinde o an geçerli (aktif ve süresi dolmamış) kodlarla çakışmayan
        /// 6 haneli kod üretir. Kod tahmin edilememesi için kriptografik üreteç kullanılır.
        /// </summary>
        private async Task<string> GenerateUniqueKeyAsync(Guid companyId, Guid extensionId, DateTime now)
        {
            var usedKeys = await _verificationCodeRepository
                .GetWhere(x => x.CompanyId == companyId
                            && x.ExtensionId == extensionId
                            && x.IsActive
                            && x.ExpireDate > now, tracking: false)
                .Select(x => x.Key)
                .ToListAsync();

            var used = new HashSet<string>(usedKeys, StringComparer.Ordinal);

            for (var attempt = 0; attempt < KeyGenerationAttemptLimit; attempt++)
            {
                var key = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
                if (used.Add(key))
                    return key;
            }

            throw AppErrors.VerificationCodeGenerationFailed;
        }

        private static VerificationCodeResponse MapToResponse(VerificationCode entity) =>
            new(
                entity.Id,
                entity.ReferenceNumber,
                entity.CompanyId,
                entity.ExtensionId,
                entity.ExtensionCode,
                entity.Key,
                entity.IsActive,
                entity.ExpireDate,
                entity.CreatedDate,
                entity.UpdatedDate);
    }
}
