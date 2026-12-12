#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Müşterinin gördüğü cevapları sayar; AiRequestLogs sayılmaz çünkü tek cevap birkaç AI çağrısı yapar (araç kullanımı).
    /// Tablolar ayrı katmanlarda olduğu için tek sorguyla okunur. Yeni AI uygulaması eklenince buraya da yazılır.
    /// </summary>
    public sealed class AiAnswerCounter(AIMessageDbContext context) : IAiAnswerCounter
    {
        /// <inheritdoc />
        public async Task<IReadOnlyList<AiAnswerDayCount>> GetDailyCountsAsync(Guid companyId, DateTime from, CancellationToken cancellationToken = default)
        {
            // Sitedeki sohbette düğme işlemlerinin (sepete ekle, adres, ödeme) yanıtı da asistan mesajıdır ama AI çalışmaz;
            // yalnız ziyaretçinin yazdığı mesajdan hemen sonraki asistan mesajı sayılır.
            // AiMessages yerel saatle, diğer ikisi UTC yazılır; abonelik tarihleri yereldir.
            return await context.Database.SqlQuery<AiAnswerDayCount>($"""
                SELECT CAST(x.LocalDate AS DATETIME2) AS [Day], COUNT(*) AS [Count]
                FROM (
                    SELECT CAST(m.CreatedDate AS DATE) AS LocalDate
                    FROM dbo.AiMessages m
                    JOIN dbo.Conversations c ON c.Id = m.ConversationId
                    WHERE c.CompanyId = {companyId} AND m.Role = N'assistant' AND m.ToolName IS NULL AND m.CreatedDate >= {from}

                    UNION ALL

                    SELECT CAST(DATEADD(MINUTE, DATEDIFF(MINUTE, GETUTCDATE(), GETDATE()), a.StartedDate) AS DATE)
                    FROM dbo.MarketplaceQuestionAiAttempts a
                    WHERE a.CompanyId = {companyId} AND a.AnswerText IS NOT NULL
                      AND a.StartedDate >= DATEADD(MINUTE, DATEDIFF(MINUTE, GETDATE(), GETUTCDATE()), {from})

                    UNION ALL

                    SELECT CAST(DATEADD(MINUTE, DATEDIFF(MINUTE, GETUTCDATE(), GETDATE()), s.CreatedDate) AS DATE)
                    FROM dbo.StorefrontChatMessages s
                    JOIN dbo.StorefrontChatSessions t ON t.Id = s.SessionId
                    CROSS APPLY (
                        SELECT TOP (1) p.RoleCode FROM dbo.StorefrontChatMessages p
                        WHERE p.SessionId = s.SessionId AND p.CreatedDate < s.CreatedDate
                        ORDER BY p.CreatedDate DESC
                    ) prev
                    WHERE t.CompanyId = {companyId} AND s.RoleCode = 2 AND prev.RoleCode = 1
                      AND s.CreatedDate >= DATEADD(MINUTE, DATEDIFF(MINUTE, GETDATE(), GETUTCDATE()), {from})
                ) x
                GROUP BY x.LocalDate
                """).ToListAsync(cancellationToken);
        }
    }
}
