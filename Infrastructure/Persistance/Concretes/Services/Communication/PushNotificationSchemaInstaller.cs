#nullable enable

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// API açılırken telefon bildirimlerinin tablolarını yoksa kurar (Migrations/2026-12-12/AddPushNotifications.sql,
    /// gömülü, idempotent; önce uygulama kodu kolonunun eski adı ModuleCode AppCode yapılır:
    /// Migrations/2026-12-12/RenameModuleCodeToAppCode.sql), uygulama içindeki bildirim listesinin tablosunu kurar
    /// (Migrations/2026-12-13/AddNotificationInbox.sql), bildirimin mail seçiminin kolonlarını ekler
    /// (Migrations/2026-12-17/AddNotificationEmail.sql), bildirimin SMS seçiminin kolon ve tablolarını ekler
    /// (Migrations/2026-12-18/AddNotificationSms.sql) ve uygulamaların kodda tanımlı bildirim tiplerini
    /// dbo.PushNotificationTypes'a yazar
    /// (<see cref="IPushNotificationSettingService.SyncTypesAsync"/>).
    /// </summary>
    /// <remarks>Kurulum başarısız olursa API yine açılır, hata loglanır; bildirimler gönderilmez.</remarks>
    public sealed class PushNotificationSchemaInstaller(IServiceScopeFactory scopeFactory, ILogger<PushNotificationSchemaInstaller> logger) : IHostedService
    {
        // Kolon adı değişikliği ayrı script'tedir: yeni adı kullanan tablo script'iyle aynı batch'te derlenemez
        private static readonly string[] ScriptResources = { "AppCode.Rename.sql", "PushNotifications.Tables.sql", "NotificationInbox.Tables.sql", "PushNotifications.Email.sql", "PushNotifications.Sms.sql" };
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
                    await using var stream = typeof(PushNotificationSchemaInstaller).Assembly.GetManifestResourceStream(resource)
                        ?? throw new InvalidOperationException($"Gömülü script bulunamadı: {resource}");
                    using var reader = new StreamReader(stream);
                    await context.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync(timeout.Token), timeout.Token);
                }

                await scope.ServiceProvider.GetRequiredService<IPushNotificationSettingService>().SyncTypesAsync(timeout.Token);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Telefon bildirimi tabloları / tipleri kurulamadı (PushSubscriptions, PushNotificationTypes …). Script elle çalıştırılmalı.");
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
