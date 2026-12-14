using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>
/// Sipariş akışı durdu: kanaldan, aynı saatlerde normalde sipariş gelirken hiç sipariş gelmiyor; ya da kanalın siparişleri art
/// arda okunamıyor (bağlantı bilgisi değişmiş olabilir).
/// </summary>
public sealed class OrderFlowStoppedRule(ISmartAlertOrderRepository orderRepository) : ISmartAlertRule
{
    private const string StoppedTopic = "stopped";
    private const string UnreadableTopic = "unreadable";

    /// <summary>Olağan sipariş sayısı son bu kadar günün aynı saatlerinden hesaplanır.</summary>
    private const int HistoryDays = 28;

    /// <summary>Bu kadar günün siparişi bilinmeden "olağan" sayılacak bir ölçü yoktur.</summary>
    private const int MinHistoryDays = 7;

    /// <summary>Art arda bu kadar okuma başarısız olursa kanal okunamıyor sayılır; tek seferlik kesinti uyarı vermez.</summary>
    private const int FailureLimit = 3;

    public string Code => SmartAlertCodes.Rules.OrderFlowStopped;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var findings = new List<SmartAlertFinding>();
        var resolvable = new HashSet<string>();
        foreach (var source in context.Sources)
        {
            if (source.OrderFailureCount >= FailureLimit)
                findings.Add(Unreadable(source));
            else if (source.OrderFailureCount == 0)
                resolvable.Add(SmartAlertSubjects.Channel(UnreadableTopic, source.CompanyExtensionId));

            if (!source.AreOrdersFresh || source.LastOrderSuccessDate is not { } asOf)
                continue;

            resolvable.Add(SmartAlertSubjects.Channel(StoppedTopic, source.CompanyExtensionId));
            if (await FindStoppedAsync(source, asOf, context, cancellationToken) is { } stopped)
                findings.Add(stopped);
        }

        return new SmartAlertRuleResult(findings, (subject, _) => resolvable.Contains(subject));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Sipariş akışı durdu", "kanalda sipariş akışı durdu");

    /// <param name="asOf">Siparişlerin en son okunduğu an; sonrası henüz bilinmez.</param>
    private async Task<SmartAlertFinding?> FindStoppedAsync(
        SmartAlertSourceState source, DateTime asOf, SmartAlertRuleContext context, CancellationToken cancellationToken)
    {
        var hours = context.Value(SmartAlertRuleCatalog.Keys.Hours);
        var lastOrderDate = await orderRepository.GetLastOrderDateAsync(source.CompanyExtensionId, cancellationToken);
        if (lastOrderDate is null || lastOrderDate > asOf.AddHours(-hours) || source.OrdersCoveredFrom is not { } coveredFrom)
            return null;

        var days = (int)Math.Min(HistoryDays, Math.Floor((asOf - coveredFrom).TotalDays - hours / 24d));
        if (days < MinHistoryDays)
            return null;

        var count = await orderRepository.CountOrdersInDailyWindowAsync(source.CompanyExtensionId, asOf, hours * 60, days, cancellationToken);
        var usual = count / (double)days;
        if (usual < context.Value(SmartAlertRuleCatalog.Keys.MinOrders))
            return null;

        return new SmartAlertFinding(
            SmartAlertSubjects.Channel(StoppedTopic, source.CompanyExtensionId),
            source.Name,
            $"Son {hours} saatte hiç sipariş gelmedi; bu saatlerde normalde ortalama {SmartAlertText.Decimal(usual)} sipariş gelir. "
                + $"Son sipariş: {SmartAlertText.DateTime(lastOrderDate.Value)}.",
            source.CompanyExtensionId);
    }

    private static SmartAlertFinding Unreadable(SmartAlertSourceState source) => new(
        SmartAlertSubjects.Channel(UnreadableTopic, source.CompanyExtensionId),
        source.Name,
        "Siparişler okunamıyor; bu sırada bu kanalın siparişleri için uyarı verilemez. Eklentiler sayfasından bağlantıyı test edin."
            + (source.LastOrderSuccessDate is { } last ? $" Son başarılı okuma: {SmartAlertText.DateTime(last)}." : string.Empty),
        source.CompanyExtensionId);
}
