using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimPolicyService : IWmsReturnClaimPolicyService
    {
        private const char CodeSeparator = ',';
        private const int MaxRuleCount = 20;
        private const int MaxRuleNameLength = 100;
        private const int MaxBonusPercent = 100;
        private const int MaxVoucherDays = 730;
        private const int MaxOrderAgeDays = 365;

        private readonly WmsHubDbContext _context;
        private readonly ICompanyAccessService _companyAccessService;

        public WmsReturnClaimPolicyService(WmsHubDbContext context, ICompanyAccessService companyAccessService)
        {
            _context = context;
            _companyAccessService = companyAccessService;
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimPolicyDto> ReadAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var policy = await _context.Set<WmsReturnClaimPolicy>().AsNoTracking()
                .FirstOrDefaultAsync(p => p.CompanyId == companyId, cancellationToken);
            if (policy is null)
                return WmsReturnClaimPolicyDto.Default;

            var rules = await _context.Set<WmsReturnClaimAutoApprovalRule>().AsNoTracking()
                .Where(r => r.CompanyId == companyId)
                .OrderBy(r => r.SortOrder)
                .ToListAsync(cancellationToken);

            return new WmsReturnClaimPolicyDto(
                policy.IsExchangeEnabled,
                policy.IsPhotoEnabled,
                policy.IsPhotoRequired,
                SplitCodes(policy.PhotoReasonCodes),
                policy.IsGiftVoucherEnabled,
                policy.GiftVoucherBonusPercent,
                policy.GiftVoucherValidDays,
                policy.IsAutoApprovalEnabled,
                rules.Select(r => new WmsReturnClaimAutoApprovalRuleDto(
                        r.Id, r.Name, SplitCodes(r.ReasonCodes), SplitCodes(r.ActionCodes),
                        r.MaxOrderAgeDays, r.MaxAmount, r.IsActive))
                    .ToList());
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimPolicyDto> GetAsync(
            Guid userId,
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);
            return await ReadAsync(companyId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimPolicyDto> SaveAsync(
            Guid userId,
            SaveWmsReturnClaimPolicyRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request?.Policy);
            var companyId = request.CompanyId;
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);

            var policy = await NormalizeAsync(companyId, request.Policy, cancellationToken);
            var now = DateTime.UtcNow;

            var row = await _context.Set<WmsReturnClaimPolicy>()
                .FirstOrDefaultAsync(p => p.CompanyId == companyId, cancellationToken);
            if (row is null)
            {
                row = new WmsReturnClaimPolicy
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    CreatedUserId = userId,
                    CreatedDate = now
                };
                _context.Set<WmsReturnClaimPolicy>().Add(row);
            }

            row.IsExchangeEnabled = policy.IsExchangeEnabled;
            row.IsPhotoEnabled = policy.IsPhotoEnabled;
            row.IsPhotoRequired = policy.IsPhotoRequired;
            row.PhotoReasonCodes = JoinCodes(policy.PhotoReasonCodes);
            row.IsGiftVoucherEnabled = policy.IsGiftVoucherEnabled;
            row.GiftVoucherBonusPercent = policy.GiftVoucherBonusPercent;
            row.GiftVoucherValidDays = policy.GiftVoucherValidDays;
            row.IsAutoApprovalEnabled = policy.IsAutoApprovalEnabled;
            row.LastUpdatedUserId = userId;
            row.UpdatedDate = now;

            await ApplyRulesAsync(userId, companyId, policy.Rules, now, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            return await ReadAsync(companyId, cancellationToken);
        }

        private async Task ApplyRulesAsync(
            Guid userId,
            Guid companyId,
            List<WmsReturnClaimAutoApprovalRuleDto> rules,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var rows = await _context.Set<WmsReturnClaimAutoApprovalRule>()
                .Where(r => r.CompanyId == companyId)
                .ToListAsync(cancellationToken);

            var keptIds = rules.Where(r => r.Id.HasValue).Select(r => r.Id!.Value).ToHashSet();
            _context.Set<WmsReturnClaimAutoApprovalRule>().RemoveRange(rows.Where(r => !keptIds.Contains(r.Id)));

            for (var index = 0; index < rules.Count; index++)
            {
                var rule = rules[index];
                var row = rows.FirstOrDefault(r => r.Id == rule.Id);
                if (row is null)
                {
                    row = new WmsReturnClaimAutoApprovalRule
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        CreatedUserId = userId,
                        CreatedDate = now
                    };
                    _context.Set<WmsReturnClaimAutoApprovalRule>().Add(row);
                }

                row.Name = rule.Name;
                row.ReasonCodes = JoinCodes(rule.ReasonCodes);
                row.ActionCodes = JoinCodes(rule.ActionCodes);
                row.MaxOrderAgeDays = rule.MaxOrderAgeDays;
                row.MaxAmount = rule.MaxAmount;
                row.SortOrder = index;
                row.IsActive = rule.IsActive;
                row.LastUpdatedUserId = userId;
                row.UpdatedDate = now;
            }
        }

        /// <summary>
        /// Sınırları denetler; şirkette artık bulunmayan neden / işlem kodlarını ayıklar. Koşulu olmayan kural bütün talepleri
        /// onaylayacağı için kaydedilmez.
        /// </summary>
        private async Task<WmsReturnClaimPolicyDto> NormalizeAsync(
            Guid companyId,
            WmsReturnClaimPolicyDto policy,
            CancellationToken cancellationToken)
        {
            if (policy.GiftVoucherBonusPercent is < 0 or > MaxBonusPercent)
                throw WmsErrors.ReturnClaimPolicyInvalid($"Hediye çekine eklenecek oran 0 ile {MaxBonusPercent} arasında olmalı.");
            if (policy.GiftVoucherValidDays is < 1 or > MaxVoucherDays)
                throw WmsErrors.ReturnClaimPolicyInvalid($"Hediye çekinin geçerlilik süresi 1 ile {MaxVoucherDays} gün arasında olmalı.");

            var rules = policy.Rules ?? [];
            if (rules.Count > MaxRuleCount)
                throw WmsErrors.ReturnClaimPolicyInvalid($"En fazla {MaxRuleCount} otomatik onay kuralı eklenebilir.");

            var reasonCodes = await _context.Set<WmsReturnClaimReason>().AsNoTracking()
                .Where(r => r.CompanyId == companyId)
                .Select(r => r.ReturnCode)
                .ToListAsync(cancellationToken);
            var actionCodes = await _context.Set<WmsAfterReturnClaimAction>().AsNoTracking()
                .Select(a => a.ActionCode)
                .ToListAsync(cancellationToken);

            var photoReasonCodes = KeepKnown(policy.PhotoReasonCodes, reasonCodes);
            if (policy.PhotoReasonCodes is { Count: > 0 } && photoReasonCodes.Count == 0)
                throw WmsErrors.ReturnClaimPolicyInvalid("Fotoğraf istenen nedenler artık tanımlı değil; yeniden seçin.");

            return policy with
            {
                PhotoReasonCodes = photoReasonCodes,
                IsPhotoRequired = policy.IsPhotoEnabled && policy.IsPhotoRequired,
                Rules = rules.Select(rule => NormalizeRule(rule, reasonCodes, actionCodes)).ToList()
            };
        }

        private static WmsReturnClaimAutoApprovalRuleDto NormalizeRule(
            WmsReturnClaimAutoApprovalRuleDto rule,
            List<string> reasonCodes,
            List<string> actionCodes)
        {
            var name = rule.Name?.Trim() ?? string.Empty;
            if (name.Length is 0 or > MaxRuleNameLength)
                throw WmsErrors.ReturnClaimPolicyInvalid($"Her kuralın adı olmalı (en fazla {MaxRuleNameLength} karakter).");
            if (rule.MaxOrderAgeDays is < 1 or > MaxOrderAgeDays)
                throw WmsErrors.ReturnClaimPolicyInvalid($"\"{name}\" kuralında sipariş günü 1 ile {MaxOrderAgeDays} arasında olmalı.");
            if (rule.MaxAmount is <= 0)
                throw WmsErrors.ReturnClaimPolicyInvalid($"\"{name}\" kuralında tutar sıfırdan büyük olmalı.");

            var normalized = rule with
            {
                Name = name,
                ReasonCodes = KeepKnown(rule.ReasonCodes, reasonCodes),
                ActionCodes = KeepKnown(rule.ActionCodes, actionCodes)
            };

            // Seçilen kodların hepsi ayıklandıysa kural "bütün nedenler" anlamına gelirdi; sessizce genişletilmez.
            var lostReasons = rule.ReasonCodes is { Count: > 0 } && normalized.ReasonCodes.Count == 0;
            var lostActions = rule.ActionCodes is { Count: > 0 } && normalized.ActionCodes.Count == 0;
            if (lostReasons || lostActions)
                throw WmsErrors.ReturnClaimPolicyInvalid($"\"{name}\" kuralında seçilen neden ya da işlem artık tanımlı değil; yeniden seçin.");

            var hasCondition = normalized.ReasonCodes.Count > 0 || normalized.ActionCodes.Count > 0
                || normalized.MaxOrderAgeDays.HasValue || normalized.MaxAmount.HasValue;
            return hasCondition
                ? normalized
                : throw WmsErrors.ReturnClaimPolicyInvalid($"\"{name}\" kuralına en az bir koşul ekleyin; koşulsuz kural bütün talepleri onaylar.");
        }

        private static List<string> KeepKnown(List<string>? codes, List<string> knownCodes) =>
            knownCodes
                .Where(known => codes?.Any(code => string.Equals(code?.Trim(), known, StringComparison.OrdinalIgnoreCase)) == true)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        private static List<string> SplitCodes(string? codes) =>
            string.IsNullOrWhiteSpace(codes)
                ? []
                : [.. codes.Split(CodeSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        private static string? JoinCodes(List<string> codes) =>
            codes.Count == 0 ? null : string.Join(CodeSeparator, codes);
    }
}
