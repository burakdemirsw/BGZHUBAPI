using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return;

/// <summary>
/// Sipariş Takip &amp; İade'nin telefon bildirimleri. Dokununca talebin detayı açılır; aynı talebin sonraki bildirimi
/// telefonda öncekinin yerine geçer. Hata yalnız loglanır, iade akışını kesmez.
/// </summary>
public sealed class WmsReturnClaimPushNotifier(
    WmsHubDbContext context,
    IPushNotificationPublisher publisher,
    ILogger<WmsReturnClaimPushNotifier> logger) : IWmsReturnClaimPushNotifier
{
    /// <inheritdoc />
    public async Task NotifyCreatedAsync(WmsReturnClaimCreatedPush claim, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!(await publisher.GetTypeStateAsync(claim.CompanyId, OrderTrackingPushTypes.NewClaim, cancellationToken)).IsEnabled)
                return;

            var reasonName = string.IsNullOrWhiteSpace(claim.ReturnReasonCode)
                ? null
                : await context.Set<WmsReturnClaimReason>().AsNoTracking()
                    .Where(r => r.CompanyId == claim.CompanyId && r.ReturnCode == claim.ReturnReasonCode)
                    .Select(r => r.ReturnReasonDescription)
                    .FirstOrDefaultAsync(cancellationToken);

            await publisher.PublishAsync(new PushNotificationMessage(
                claim.CompanyId,
                OrderTrackingPushTypes.NewClaim,
                claim.ApprovalRuleName is null
                    ? $"Yeni iade talebi · {claim.ClaimNumber}"
                    : $"İade talebi kendiliğinden onaylandı · {claim.ClaimNumber}",
                BuildBody(claim, reasonName),
                $"{OrderTrackingPushTypes.ClaimsMenuUrl}/{claim.ClaimId}",
                $"otp-claim-{claim.ClaimId:N}",
                [claim.ClaimId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "İade talebi bildirimi gönderilemedi. CompanyId={CompanyId} ClaimNumber={ClaimNumber}",
                claim.CompanyId, claim.ClaimNumber);
        }
    }

    /// <summary>"Sipariş 1234 · Beden uymadı · 2 ürün. Dikkat: iade kargosu açılamadı."</summary>
    private static string BuildBody(WmsReturnClaimCreatedPush claim, string? reasonName)
    {
        var parts = new List<string> { $"Sipariş {claim.OrderNumber}" };
        if (!string.IsNullOrWhiteSpace(reasonName ?? claim.ReturnReasonCode))
            parts.Add((reasonName ?? claim.ReturnReasonCode)!.Trim());
        if (claim.ItemCount > 0)
            parts.Add($"{claim.ItemCount} ürün");
        if (claim.ApprovalRuleName is not null)
            parts.Add($"Kural: {claim.ApprovalRuleName}");

        var warnings = new List<string>();
        if (claim.CargoFailed)
            warnings.Add("iade kargosu açılamadı");
        if (claim.SmsFailed)
            warnings.Add("müşteriye SMS gitmedi");

        var body = string.Join(" · ", parts);
        return warnings.Count == 0 ? body : $"{body}. Dikkat: {string.Join(", ", warnings)}.";
    }
}
