using System;
using System.Collections.Generic;
using System.Linq;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>Otomatik onay kurallarına bakılacak talep.</summary>
    /// <param name="ReasonCodes">Satırların iade nedenleri; nedeni olmayan satır null.</param>
    /// <param name="TotalAmount">Ürünlerin tutarı (KDV dahil); bilinmiyorsa null.</param>
    internal sealed record WmsReturnClaimApprovalCandidate(
        IReadOnlyCollection<string?> ReasonCodes,
        string? ActionCode,
        DateTime? OrderDate,
        DateTime ClaimDate,
        decimal? TotalAmount);

    /// <summary>
    /// Talebin uyduğu ilk otomatik onay kuralı. Bilinmeyen değer (sipariş tarihi, tutar, neden) koşulu sağlamış sayılmaz;
    /// talep personele kalır.
    /// </summary>
    internal static class WmsReturnClaimAutoApprovalMatcher
    {
        public static WmsReturnClaimAutoApprovalRuleDto? Match(
            WmsReturnClaimPolicyDto policy,
            WmsReturnClaimApprovalCandidate candidate) =>
            policy.IsAutoApprovalEnabled
                ? policy.Rules.FirstOrDefault(rule => rule.IsActive && IsMatch(rule, candidate))
                : null;

        private static bool IsMatch(WmsReturnClaimAutoApprovalRuleDto rule, WmsReturnClaimApprovalCandidate candidate)
        {
            if (rule.ReasonCodes.Count > 0
                && (candidate.ReasonCodes.Count == 0 || !candidate.ReasonCodes.All(code => Contains(rule.ReasonCodes, code))))
                return false;

            if (rule.ActionCodes.Count > 0 && !Contains(rule.ActionCodes, candidate.ActionCode))
                return false;

            if (rule.MaxOrderAgeDays is { } days
                && (candidate.OrderDate is not { } orderDate || (candidate.ClaimDate.Date - orderDate.Date).TotalDays > days))
                return false;

            return rule.MaxAmount is not { } maxAmount
                || (candidate.TotalAmount is { } amount and > 0 && amount <= maxAmount);
        }

        private static bool Contains(List<string> codes, string? code) =>
            !string.IsNullOrWhiteSpace(code) && codes.Contains(code.Trim(), StringComparer.OrdinalIgnoreCase);
    }
}
