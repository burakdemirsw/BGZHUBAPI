#nullable enable

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// API açılırken AI loglarının yeni kolonlarını ve kur tablosunu yoksa kurar: AiRequestLogs.Source / SourceRecordId
    /// (Migrations/Ai/2026-12-11/AddAiRequestLogSource.sql), dbo.ExchangeRates ve AiRequestLogs.LocalCurrencyCode /
    /// ExchangeRate / LocalCost (AddAiLocalCost.sql); ortak bilgi bankası dbo.KnowledgeBaseTypes / KnowledgeBaseEntries
    /// ve AI Sohbet'in varsayılan talimatları (Migrations/Ai/2026-12-12/AddKnowledgeBase.sql; AI Sohbet talimatını
    /// buradan okur), Soru &amp; Cevap ve Web Sitesi AI Asistanı kayıtlarının bu tabloya bir kerelik taşınması
    /// (Migrations/Ai/2026-12-12/MoveAppKnowledgeToKnowledgeBase.sql; tablolardan sonra çalışır), AI uygulamalarının modeli
    /// dbo.AiAppModelSettings ve asistan / AI Sohbet Ayarları'ndan bir kerelik taşıma
    /// (Migrations/Ai/2026-12-12/AddAiAppModelSettings.sql), AI Sohbet'in özel raporları (AddAiReports.sql) ve kayıtlı Nebim
    /// sorgularının sıralaması (Migrations/Extension/2026-12-13/AddNebimCustomQueryOrderBy.sql), şirkete özel OpenAI
    /// anahtarları dbo.CompanyAiKeys (Migrations/Ai/2026-12-13/AddCompanyAiKeys.sql), şirketlerin Claude
    /// çalışma alanları dbo.CompanyClaudeWorkspaces (Migrations/Ai/2026-12-14/AddCompanyClaudeWorkspaces.sql), AI sohbetinin bağlı olduğu müşteri
    /// kaydı Conversations.SourceAppCode / SourceRecordId (Migrations/Ai/2026-12-14/AddConversationSource.sql), AI uygulamalarının
    /// cevap kuralları dbo.AiAppAnswerSettings (Migrations/Ai/2026-12-15/AddAiAppAnswerSettings.sql), sohbetin adı, sabitleme ve
    /// bölümler (Migrations/Ai/2026-12-15/AddConversationSections.sql), AI Sohbet'te soruya eklenen dosyalar dbo.AiChatAttachments
    /// (Migrations/Ai/2026-12-15/AddAiChatAttachments.sql), AI Sohbet'ten giden maillerin kaydı dbo.AiChatMails
    /// (Migrations/Ai/2026-12-16/AddAiChatMails.sql), AI Sohbet kısayolları dbo.AiReports.Command
    /// (Migrations/Ai/2026-12-16/AddAiReportCommand.sql), AI Sohbet'te sesin şirket ayarı dbo.AiChatVoiceSettings
    /// (Migrations/Ai/2026-12-16/AddAiChatVoiceSettings.sql). Önce uygulama kodu
    /// kolonlarının eski adı (ModuleCode) AppCode yapılır (Migrations/2026-12-12/RenameModuleCodeToAppCode.sql). Script'ler
    /// projeye gömülüdür ve idempotenttir; elle çalıştırmak da güvenlidir.
    /// </summary>
    /// <remarks>
    /// Kolonlar olmadan AiRequestLogs'a yazılamaz ve log yazma hatası yutulduğu için AI kullanımı sessizce kaybolur:
    /// script'in yayından önce çalıştırılması unutulursa diye kurulum, istek kabul edilmeden önce yapılır. Kurulum
    /// başarısız olursa API yine açılır, hata loglanır.
    /// </remarks>
    public sealed class AiCostSchemaInstaller(IServiceScopeFactory scopeFactory, ILogger<AiCostSchemaInstaller> logger) : IHostedService
    {
        // Sohbetin okudukları önce: onlar olmadan hiçbir AI sohbeti çalışmaz, öndeki bir script'in hatası onları engellememeli
        private static readonly string[] ScriptResources = { "ConversationSource.Tables.sql", "ConversationSections.Tables.sql", "AiChatAttachments.Tables.sql", "AiAppAnswerSettings.Tables.sql", "AiRequestLogSource.Tables.sql", "AiLocalCost.Tables.sql", "AppCode.Rename.sql",
            "KnowledgeBase.Tables.sql", "KnowledgeBase.AppMove.sql", "AiAppModelSettings.Tables.sql", "AiReports.Tables.sql", "NebimCustomQueries.OrderBy.sql",
            "CompanyAiKeys.Tables.sql", "CompanyClaudeWorkspaces.Tables.sql", "AiChatMails.Tables.sql", "AiReports.Command.sql",
            "AiChatVoiceSettings.Tables.sql" };
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            try
            {
                using var scope = scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AIMessageDbContext>();

                foreach (var resource in ScriptResources)
                {
                    await using var stream = typeof(AiCostSchemaInstaller).Assembly.GetManifestResourceStream(resource)
                        ?? throw new InvalidOperationException($"Gömülü script bulunamadı: {resource}");
                    using var reader = new StreamReader(stream);
                    var script = await reader.ReadToEndAsync(timeout.Token);

                    await context.Database.ExecuteSqlRawAsync(script, timeout.Token);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "AI tabloları / kolonları kurulamadı (Conversations.Source, ConversationSections, AiChatAttachments, AiAppAnswerSettings, AiRequestLogs, ExchangeRates, KnowledgeBase, AiAppModelSettings, AiReports, NebimCustomQueries.OrderBy, CompanyAiKeys, CompanyClaudeWorkspaces, AiChatMails, AiReports.Command, AiChatVoiceSettings). Script'ler elle çalıştırılmalı.");
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
