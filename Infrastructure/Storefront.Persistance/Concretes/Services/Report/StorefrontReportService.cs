using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Report;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Report;

/// <inheritdoc />
/// <remarks>
/// Dönemin mesajları (oturum, rol, zaman) tek sorguyla okunur, sayılar bellekte çıkarılır: yanıt süresi ve mesai hesabı
/// mesajların sırasına ve sitenin saatlerine baktığından SQL'de gruplanamaz.
/// </remarks>
public class StorefrontReportService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontReportSetting> settingRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository) : IStorefrontReportService
{
    /// <summary>Dönem verilmezse bugünle birlikte son bu kadar gün.</summary>
    private const int DefaultDays = 30;
    private const int MaxDays = 366;
    /// <summary>Eşdeğer çalışan hesabında bir ayın gün sayısı.</summary>
    private const decimal DaysPerMonth = 30m;
    private const int HoursPerDay = 24;

    private const decimal DefaultMinutesPerReply = 2m;
    /// <summary>Haftada 45 saat × 4,33 hafta.</summary>
    private const int DefaultMonthlyWorkHours = 195;
    private const decimal MinMinutesPerReply = 0.1m;
    private const decimal MaxMinutesPerReply = 60m;
    private const int MinMonthlyWorkHours = 1;
    private const int MaxMonthlyWorkHours = 744;
    private const decimal MaxHourlyCost = 100_000m;

    /// <inheritdoc />
    public async Task<StorefrontReportResponse> GetReportAsync(Guid userId, StorefrontReportRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var (start, end) = ResolveRange(request.StartDate, request.EndDate);
        var period = StorefrontPanelPeriod.Create(start, end);

        var sessions = sessionRepository.GetWhere(s => s.CompanyId == companyId, tracking: false);
        var rows = await messageRepository
            .GetWhere(m => m.CreatedDate >= period.From && m.CreatedDate < period.To, tracking: false)
            .Join(sessions, m => m.SessionId, s => s.Id, (m, s) => new { m.SessionId, s.WidgetId, m.RoleCode, m.CreatedDate, IsWaiting = s.OperatorRequestedDate != null })
            .Select(r => new MessageRow(r.SessionId, r.WidgetId, r.RoleCode, r.CreatedDate, r.IsWaiting))
            .ToListAsync(cancellationToken);
        var schedules = await ReadSchedulesAsync(companyId, cancellationToken);
        var settings = await ReadSettingsAsync(companyId, cancellationToken);
        var sales = await ReadSalesAsync(companyId, period, cancellationToken);

        var counter = new Counter(start, end);
        foreach (var session in rows.GroupBy(r => r.SessionId))
            counter.AddSession(session.OrderBy(r => r.CreatedDate).ToList(), schedules.For(session.First().WidgetId));

        var usedSchedules = rows.Count > 0
            ? rows.Select(r => r.WidgetId).Distinct().Select(schedules.For).ToList()
            : schedules.All;
        var totals = new StorefrontReportTotals(counter.Conversations, counter.VisitorMessages, counter.AssistantReplies, counter.OperatorReplies);
        return new StorefrontReportResponse(
            start,
            end,
            totals,
            new StorefrontReportResolution(
                counter.AiOnly,
                counter.Operator,
                counter.WaitingOperator,
                counter.Unanswered,
                Percent(counter.AiOnly, counter.Conversations)),
            new StorefrontReportResponseTimes(ToResponseTime(counter.AssistantDelays), ToResponseTime(counter.OperatorDelays)),
            new StorefrontReportOutOfHours(
                counter.OutOfHoursVisitorMessages,
                counter.OutOfHoursAssistantReplies,
                counter.OutOfHoursConversations,
                usedSchedules.Any(s => s.IsDefault),
                string.Join("; ", usedSchedules.Select(s => s.Hours.ScheduleText).Distinct())),
            ToSavings(counter.AssistantReplies, (end - start).Days + 1, settings),
            counter.Days(),
            Enumerable.Range(0, HoursPerDay).Select(h => new StorefrontReportHour(h, counter.HourlyVisitorMessages[h])).ToList(),
            sales with { OrderRate = Percent(sales.InChat.Orders + sales.OnSite.Orders, counter.Conversations) });
    }

    /// <summary>Sohbette verilen siparişler + sohbetten sonra sitede verilenler (kesin / olası); OrderRate çağıranda yazılır.</summary>
    private async Task<StorefrontReportSales> ReadSalesAsync(Guid companyId, StorefrontPanelPeriod period, CancellationToken cancellationToken)
    {
        var chatOrders = orderRepository.GetWhere(
            o => o.CompanyId == companyId && o.StatusCode == StorefrontCodes.OrderStatuses.Sent
                && (o.SentDate ?? o.CreatedDate) >= period.From && (o.SentDate ?? o.CreatedDate) < period.To,
            tracking: false);
        var inChat = new StorefrontReportSalesRow(
            await chatOrders.CountAsync(cancellationToken),
            await chatOrders.SumAsync(o => (decimal?)o.GrandTotal, cancellationToken) ?? 0);

        var siteOrders = await attributedRepository
            .GetWhere(a => a.CompanyId == companyId && a.CreatedDate >= period.From && a.CreatedDate < period.To, tracking: false)
            .Select(a => new { a.MatchType, a.Amount, a.IsAmountConfirmed, a.ExternalStatusCode })
            .ToListAsync(cancellationToken);
        var counted = siteOrders
            .Where(a => a.ExternalStatusCode is not { } status || !StorefrontAttributionCodes.ExcludedTicimaxStatuses.Contains(status))
            .ToList();
        var onSite = counted.Where(a => StorefrontAttributionCodes.MatchTypes.Certain.Contains(a.MatchType)).ToList();
        var probable = counted.Where(a => !StorefrontAttributionCodes.MatchTypes.Certain.Contains(a.MatchType)).ToList();
        var onSiteRow = new StorefrontReportSalesRow(onSite.Count, onSite.Sum(a => a.Amount ?? 0));

        return new StorefrontReportSales(
            inChat,
            onSiteRow,
            new StorefrontReportSalesRow(probable.Count, probable.Sum(a => a.Amount ?? 0)),
            inChat.Revenue + onSiteRow.Revenue,
            onSite.Count(a => !a.IsAmountConfirmed),
            siteOrders.Count - counted.Count,
            0,
            StorefrontAttributionCodes.WindowDays);
    }

    /// <inheritdoc />
    public async Task<StorefrontReportSettingsResponse> GetSettingsAsync(Guid userId, CancellationToken cancellationToken = default)
        => await ReadSettingsAsync(await RequireCompanyIdAsync(userId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontReportSettingsResponse> SaveSettingsAsync(Guid userId, StorefrontReportSettingsRequest request, CancellationToken cancellationToken = default)
    {
        if (request.MinutesPerReply is < MinMinutesPerReply or > MaxMinutesPerReply)
            throw StorefrontErrors.ReportMinutesPerReplyInvalid(MinMinutesPerReply, MaxMinutesPerReply);
        if (request.MonthlyWorkHours is < MinMonthlyWorkHours or > MaxMonthlyWorkHours)
            throw StorefrontErrors.ReportMonthlyWorkHoursInvalid(MinMonthlyWorkHours, MaxMonthlyWorkHours);
        if (request.HourlyCost is < 0 or > MaxHourlyCost)
            throw StorefrontErrors.ReportHourlyCostInvalid(MaxHourlyCost);

        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var now = DateTime.UtcNow;
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new StorefrontReportSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        setting.MinutesPerReply = Math.Round(request.MinutesPerReply, 2);
        setting.MonthlyWorkHours = request.MonthlyWorkHours;
        // 0 girilmesi "maliyet yok" demektir; kazanç 0 TL yazmaz, hiç hesaplanmaz.
        setting.HourlyCost = request.HourlyCost is { } cost && cost > 0 ? Math.Round(cost, 2) : null;
        setting.UpdatedByUserId = userId;
        setting.UpdatedDate = now;
        await settingRepository.SaveChangesAsync();
        return ToResponse(setting);
    }

    private static StorefrontReportSavings ToSavings(int assistantReplies, int periodDays, StorefrontReportSettingsResponse settings)
    {
        var savedHours = assistantReplies * settings.MinutesPerReply / 60m;
        var staffHours = settings.MonthlyWorkHours * periodDays / DaysPerMonth;
        return new StorefrontReportSavings(
            settings,
            Math.Round(savedHours, 1),
            staffHours > 0 ? Math.Round(savedHours / staffHours, 2) : 0,
            settings.HourlyCost is { } hourlyCost ? Math.Round(savedHours * hourlyCost, 0) : null);
    }

    private static StorefrontReportResponseTime ToResponseTime(List<double> delays)
    {
        if (delays.Count == 0)
            return new StorefrontReportResponseTime(0, null, null);

        delays.Sort();
        var middle = delays.Count / 2;
        var median = delays.Count % 2 == 1 ? delays[middle] : (delays[middle - 1] + delays[middle]) / 2;
        return new StorefrontReportResponseTime(delays.Count, (int)Math.Round(delays.Average()), (int)Math.Round(median));
    }

    private static decimal Percent(int part, int total) => total == 0 ? 0 : Math.Round(part * 100m / total, 1);

    private async Task<StorefrontReportSettingsResponse> ReadSettingsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        return setting is null
            ? new StorefrontReportSettingsResponse(DefaultMinutesPerReply, DefaultMonthlyWorkHours, null, true)
            : ToResponse(setting);
    }

    private static StorefrontReportSettingsResponse ToResponse(StorefrontReportSetting setting)
        => new(setting.MinutesPerReply, setting.MonthlyWorkHours, setting.HourlyCost, false);

    private async Task<Schedules> ReadSchedulesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var widgets = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .Select(w => new { w.Id, w.WorkingHoursJson })
            .ToListAsync(cancellationToken);
        return new Schedules(widgets.ToDictionary(w => w.Id, w => StorefrontWorkingHours.ForReport(w.WorkingHoursJson)));
    }

    private static (DateTime Start, DateTime End) ResolveRange(DateTime? startDate, DateTime? endDate)
    {
        var end = (endDate ?? StorefrontPanelPeriod.Today(DateTime.UtcNow)).Date;
        var start = (startDate ?? end.AddDays(1 - DefaultDays)).Date;
        if (start > end || (end - start).Days + 1 > MaxDays)
            throw StorefrontErrors.ReportRangeInvalid(MaxDays);
        return (start, end);
    }

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    private sealed record MessageRow(Guid SessionId, Guid WidgetId, byte RoleCode, DateTime CreatedDate, bool IsWaitingOperator);

    /// <summary>Sitelerin rapordaki mesai saatleri; sitesi bulunamayan sohbet varsayılan saatlerle sayılır.</summary>
    private sealed class Schedules(Dictionary<Guid, (StorefrontWorkingHours Hours, bool IsDefault)> byWidget)
    {
        private readonly (StorefrontWorkingHours Hours, bool IsDefault) _fallback = StorefrontWorkingHours.ForReport(null);

        public (StorefrontWorkingHours Hours, bool IsDefault) For(Guid widgetId)
            => byWidget.TryGetValue(widgetId, out var schedule) ? schedule : _fallback;

        public List<(StorefrontWorkingHours Hours, bool IsDefault)> All
            => byWidget.Count > 0 ? byWidget.Values.ToList() : [_fallback];
    }

    /// <summary>Dönemin sayaçları; sohbetler tek tek, mesajları zaman sırasıyla eklenir.</summary>
    private sealed class Counter(DateTime start, DateTime end)
    {
        private readonly Dictionary<DateTime, int[]> _days = [];

        public int Conversations { get; private set; }
        public int VisitorMessages { get; private set; }
        public int AssistantReplies { get; private set; }
        public int OperatorReplies { get; private set; }
        public int AiOnly { get; private set; }
        public int Operator { get; private set; }
        public int WaitingOperator { get; private set; }
        public int Unanswered { get; private set; }
        public int OutOfHoursVisitorMessages { get; private set; }
        public int OutOfHoursAssistantReplies { get; private set; }
        public int OutOfHoursConversations { get; private set; }
        public List<double> AssistantDelays { get; } = [];
        public List<double> OperatorDelays { get; } = [];
        public int[] HourlyVisitorMessages { get; } = new int[HoursPerDay];

        /// <summary>
        /// Yanıt süresi: ziyaretçinin cevapsız ilk mesajından sonraki ilk asistan / temsilci mesajına kadar. Ziyaretçi
        /// mesajı olmayan sohbetin cevapları toplamlara girer ama sohbet sayılmaz.
        /// </summary>
        public void AddSession(List<MessageRow> messages, (StorefrontWorkingHours Hours, bool IsDefault) schedule)
        {
            DateTime? waitingSince = null;
            bool hasVisitor = false, hasAssistant = false, hasOperator = false;
            foreach (var message in messages)
            {
                var local = StorefrontWorkingHours.ToTurkeyTime(message.CreatedDate);
                var inHours = schedule.Hours.IsWorkingTime(local);
                var day = Day(local.Date);
                switch (message.RoleCode)
                {
                    case StorefrontCodes.MessageRoles.Visitor:
                        VisitorMessages++;
                        day[(int)DayField.VisitorMessages]++;
                        HourlyVisitorMessages[local.Hour]++;
                        if (!inHours)
                            OutOfHoursVisitorMessages++;
                        if (!hasVisitor)
                        {
                            hasVisitor = true;
                            day[(int)DayField.Conversations]++;
                            if (!inHours)
                                OutOfHoursConversations++;
                        }
                        waitingSince ??= message.CreatedDate;
                        break;
                    case StorefrontCodes.MessageRoles.Assistant:
                        AssistantReplies++;
                        day[(int)DayField.AssistantReplies]++;
                        hasAssistant = true;
                        if (!inHours)
                            OutOfHoursAssistantReplies++;
                        AddDelay(AssistantDelays, ref waitingSince, message.CreatedDate);
                        break;
                    case StorefrontCodes.MessageRoles.Operator:
                        OperatorReplies++;
                        day[(int)DayField.OperatorReplies]++;
                        hasOperator = true;
                        AddDelay(OperatorDelays, ref waitingSince, message.CreatedDate);
                        break;
                }
            }

            if (!hasVisitor)
                return;
            Conversations++;
            if (hasOperator)
                Operator++;
            else if (messages[0].IsWaitingOperator)
                WaitingOperator++;
            else if (hasAssistant)
                AiOnly++;
            else
                Unanswered++;
        }

        /// <summary>Mesaj olmayan günler de sıfırla döner; grafikte boşluk kalmaz.</summary>
        public List<StorefrontReportDay> Days()
            => Enumerable.Range(0, (end - start).Days + 1)
                .Select(i => start.AddDays(i))
                .Select(date => _days.TryGetValue(date, out var d)
                    ? new StorefrontReportDay(date, d[(int)DayField.Conversations], d[(int)DayField.VisitorMessages],
                        d[(int)DayField.AssistantReplies], d[(int)DayField.OperatorReplies])
                    : new StorefrontReportDay(date, 0, 0, 0, 0))
                .ToList();

        private static void AddDelay(List<double> delays, ref DateTime? waitingSince, DateTime repliedAt)
        {
            if (waitingSince is not { } since)
                return;
            delays.Add(Math.Max(0, (repliedAt - since).TotalSeconds));
            waitingSince = null;
        }

        private int[] Day(DateTime date)
        {
            if (!_days.TryGetValue(date, out var counts))
                _days[date] = counts = new int[4];
            return counts;
        }

        private enum DayField { Conversations, VisitorMessages, AssistantReplies, OperatorReplies }
    }
}
