using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.DTOs.CompanyReport;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>Şirket Raporları: AI Sohbet. Uygulamanın kendi raporu gibi AI istek loglarından okunur.</summary>
    public sealed class AiChatCompanyReportSource(IAiRequestLogRepository logRepository) : ICompanyReportSource
    {
        private const decimal MillisecondsPerSecond = 1000m;

        private const string Answers = "answers";
        private const string Failed = "failed";
        private const string DurationSeconds = "durationSeconds";
        private const string Conversations = "conversations";
        private const string Users = "users";

        /// <inheritdoc />
        public string AppCode => AppCodes.AiChat;

        /// <inheritdoc />
        public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
        [
            new(Answers, "AI cevabı", "AI'ın sohbette verdiği cevap", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Answers]),
            new(Conversations, "Sohbet", "Dönemde soru sorulan sohbet", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Conversations]),
            new(Users, "Kullanan kişi", "Dönemde en az bir soru soran kullanıcı", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Users]),
            new("averageSeconds", "Ort. cevap süresi", "AI'ın bir cevabı ortalama hazırlama süresi",
                CompanyReportFormats.Seconds, CompanyReportGoals.Down, s => s.Average(DurationSeconds, Answers)),
            new(Failed, "Hatalı", "Cevap verilemeyen soru", CompanyReportFormats.Count, CompanyReportGoals.Down, s => s[Failed]),
        ];

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
        {
            // Log tarihleri sunucu saatiyle yazılır (AiRequestLogService.CreateAsync).
            var from = period.FromUtc.ToLocalTime();
            var to = period.ToUtc.ToLocalTime();
            var rows = await logRepository
                .GetWhere(x => x.Source == AiRequestSources.AiChat && x.CreatedDate >= from && x.CreatedDate < to, tracking: false)
                .GroupBy(x => x.CompanyId)
                .Select(g => new
                {
                    CompanyId = g.Key,
                    Answers = g.Count(),
                    Failed = g.Sum(x => x.IsSuccess ? 0 : 1),
                    DurationMs = g.Sum(x => x.DurationMs) ?? 0,
                    Conversations = g.Select(x => x.ConversationId).Distinct().Count(),
                    Users = g.Select(x => x.UserId).Distinct().Count(),
                })
                .ToListAsync(cancellationToken);

            return rows.ToDictionary(r => r.CompanyId, r => new CompanyReportSums
            {
                [Answers] = r.Answers,
                [Failed] = r.Failed,
                [DurationSeconds] = r.DurationMs / MillisecondsPerSecond,
                [Conversations] = r.Conversations,
                [Users] = r.Users,
            });
        }

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
        {
            var rows = await logRepository
                .GetWhere(x => x.Source == AiRequestSources.AiChat, tracking: false)
                .GroupBy(x => x.CompanyId)
                .Select(g => new { CompanyId = g.Key, Date = g.Max(x => x.CreatedDate) })
                .ToListAsync(cancellationToken);
            return rows.ToDictionary(r => r.CompanyId, r => DateTime.SpecifyKind(r.Date, DateTimeKind.Local).ToUniversalTime());
        }
    }
}
