#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Terminalden yayının tablolarını yoksa kurar: koruma (DeployAllowedIps, DeployNotifyEmails, BlockedIps;
    /// Migrations/2026-12-11/AddDeploySecurity.sql) ve sürüm notları (ReleaseNotes; AddReleaseNotes.sql). Script'ler
    /// projeye gömülüdür ve idempotenttir.
    /// </summary>
    // DeployAccessService, BlockedIpService ve ReleaseNoteService ortak kullanır. Süreç boyunca bir kez çalışır;
    // başarısız olursa sonraki çağrıda tekrar denenir.
    internal static class DeploySchema
    {
        private static readonly string[] ScriptResources = { "DeploySecurity.Tables.sql", "ReleaseNotes.Tables.sql" };

        private static readonly object RunLock = new();
        private static Lazy<Task>? _run;

        /// <summary>
        /// Tabloları kurar; hata fırlatmaz, hatayı AppLogs'a yazar.
        /// </summary>
        public static async Task EnsureAsync(AIMessageDbContext context, ILogService logService)
        {
            Lazy<Task> run;
            lock (RunLock)
            {
                _run ??= new Lazy<Task>(() => CreateTablesAsync(context));
                run = _run;
            }

            try
            {
                await run.Value;
            }
            catch (Exception ex)
            {
                // Kayıt silinir ki sonraki çağrıda tekrar denensin; hatayı yalnız silen yazar
                bool isRemoved;
                lock (RunLock)
                {
                    isRemoved = ReferenceEquals(_run, run);
                    if (isRemoved)
                        _run = null;
                }

                if (isRemoved)
                {
                    try
                    {
                        await logService.LogWarningAsync(
                            $"Yayın tabloları kurulamadı: {ex.InnerException?.Message ?? ex.Message}",
                            nameof(DeploySchema), "-", "-", "-", "-");
                    }
                    catch
                    {
                        // veritabanına ulaşılamıyorsa log da yazılamaz
                    }
                }
            }
        }

        // Lazy ilk çağıranın context'iyle çalışır; diğer çağıranlar aynı görevi bekler
        private static async Task CreateTablesAsync(AIMessageDbContext context)
        {
            foreach (string resource in ScriptResources)
            {
                await using Stream stream =
                    typeof(DeploySchema).Assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Gömülü script bulunamadı: {resource}");
                using StreamReader reader = new(stream);
                string script = await reader.ReadToEndAsync();

                await context.Database.ExecuteSqlRawAsync(script);
            }
        }
    }
}
