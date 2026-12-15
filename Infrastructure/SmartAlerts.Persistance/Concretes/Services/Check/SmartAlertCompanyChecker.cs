using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Rules;

namespace SmartAlerts.Persistance.Concretes.Services.Check;

/// <summary>Tek şirketin kontrol turu: zamanı gelen kanalları okur, uyarıları değerlendirir, eski kayıtları siler.</summary>
public sealed class SmartAlertCompanyChecker(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertOrderRepository orderRepository,
    SmartAlertOrderReader orderReader,
    SmartAlertProductReader productReader,
    SmartAlertEvaluator evaluator,
    ILogService logService,
    ILogger<SmartAlertCompanyChecker> logger)
{
    private const string LogSource = "SmartAlerts";

    /// <summary>Görev tam zamanında çalışmaz; aralığın dolmasına bu kadar kala okuma yapılır.</summary>
    private static readonly TimeSpan DueTolerance = TimeSpan.FromMinutes(1);

    /// <summary>Okuma bu kadar aralıktır yenilenmediyse kanalın verisi eskidir, onunla karar verilmez.</summary>
    private const int StaleIntervalCount = 3;

    /// <summary>Siparişler en uzun geriye bakıştan biraz uzun saklanır.</summary>
    private static readonly TimeSpan OrderRetention = TimeSpan.FromDays(SmartAlertRuleCatalog.MaxDays + 15);

    private static readonly TimeSpan ResolvedAlertRetention = TimeSpan.FromDays(180);

    public async Task CheckAsync(Guid companyId, SmartAlertCheckOptions options, CancellationToken cancellationToken)
    {
        var channels = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .ToDictionary(c => c.CompanyExtensionId);
        var sources = (await GetSourcesAsync(companyId, cancellationToken)).Where(s => channels.ContainsKey(s.CompanyExtensionId)).ToList();

        var hasRead = false;
        var isCatchUpFinished = false;
        foreach (var source in sources.Where(s => channels[s.CompanyExtensionId].IsReady))
        {
            var channel = channels[source.CompanyExtensionId];
            if (IsDue(source.LastOrderRunDate, options.OrderIntervalMinutes))
            {
                var otherCodes = sources.Select(s => channels[s.CompanyExtensionId].ProviderCode).Where(code => code != channel.ProviderCode).ToList();
                isCatchUpFinished |= await ReadOrdersAsync(source, channel, otherCodes, options, cancellationToken);
                hasRead = true;
            }
        }

        // Ürünler siparişlerden sonra okunur: yeni gelen sipariş satırları aynı turda ürünlere bağlanır. Uzun okuma yeni bittiyse
        // ürünlerin zamanı beklenmez; yoksa haftaların satışı bağlanmadan değerlendirilir, ürün az satmış görünür.
        foreach (var source in sources.Where(s => channels[s.CompanyExtensionId].IsReady))
        {
            var channel = channels[source.CompanyExtensionId];
            if (productReader.IsSupported(channel.ProviderCode)
                && (isCatchUpFinished || IsDue(source.LastProductRunDate, ProductIntervalMinutes(source, options))))
            {
                await ReadProductsAsync(source, channel, options, cancellationToken);
                hasRead = true;
            }
        }

        var states = (await GetSourcesAsync(companyId, cancellationToken))
            .Where(s => channels.ContainsKey(s.CompanyExtensionId))
            .Select(s => ToState(s, channels[s.CompanyExtensionId], options))
            .ToList();
        await evaluator.EvaluateAsync(companyId, states, cancellationToken);

        if (hasRead)
            await DeleteOldRecordsAsync(companyId, cancellationToken);
    }

    private Task<List<SmartAlertSource>> GetSourcesAsync(Guid companyId, CancellationToken cancellationToken)
        => sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false).ToListAsync(cancellationToken);

    /// <summary>Kanalın siparişlerini okur; uzun okuma (ilk okuma, kesinti sonrası) bu turda tamamlandıysa true döner.</summary>
    private async Task<bool> ReadOrdersAsync(
        SmartAlertSource source, SmartAlertChannel channel, List<string> otherCodes, SmartAlertCheckOptions options, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var traits = SmartAlertChannels.Get(channel.ProviderCode);
        var window = SmartAlertReadWindow.For(source, traits, options.InitialLookbackDays, startedAt);
        SmartAlertOrderReadResult? result = null;
        var error = await ReadAsync("siparişleri", channel, source.OrderFailureCount, async () =>
        {
            result = await orderReader.ReadAsync(
                channel, window, otherCodes, readUntil => UpdateSourceAsync(source.Id, s => SaveProgress(s, window, readUntil)), cancellationToken);
            return result.Count;
        }, cancellationToken);

        await UpdateSourceAsync(source.Id, s =>
        {
            // Bugüne yetişemeyen okuma sonraki turda beklemeden sürer.
            s.LastOrderRunDate = result is { IsCompleted: false } ? null : startedAt;
            s.LastOrderError = error;
            s.OrderFailureCount = error is null ? 0 : s.OrderFailureCount + 1;
            if (result is { IsCompleted: true })
            {
                s.LastOrderSuccessDate = window.End;
                s.OrdersCoveredFrom = window.CoveredFrom;
            }
        });

        return result is { IsCompleted: true } && window.IsCatchUp(traits);
    }

    /// <summary>
    /// Uzun okumanın ilerlemesi: kalan günler okunamazsa sonraki tur buradan sürer. İlerleyen okuma "art arda başarısız" sayılmaz.
    /// </summary>
    private static void SaveProgress(SmartAlertSource source, SmartAlertReadWindow window, DateTime readUntil)
    {
        source.LastOrderSuccessDate = readUntil;
        source.OrdersCoveredFrom = window.CoveredFrom;
        source.OrderFailureCount = 0;
    }

    private async Task ReadProductsAsync(
        SmartAlertSource source, SmartAlertChannel channel, SmartAlertCheckOptions options, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var linesSince = startedAt.AddDays(-SmartAlertRuleCatalog.MaxDays);
        var error = await ReadAsync("ürünleri", channel, source.ProductFailureCount,
            () => productReader.ReadAsync(channel, options.MaxProductPages, linesSince, cancellationToken), cancellationToken);

        await UpdateSourceAsync(source.Id, s =>
        {
            s.LastProductRunDate = startedAt;
            s.LastProductError = error;
            s.ProductFailureCount = error is null ? 0 : s.ProductFailureCount + 1;
            if (error is null)
                s.LastProductSuccessDate = DateTime.UtcNow;
        });
    }

    /// <summary>Okumayı çalıştırır; başarısızsa ekranda gösterilecek mesajı döner.</summary>
    /// <param name="failureCount">Bundan önce art arda başarısız olan okuma; neden yalnız ilkinde günlüğe yazılır.</param>
    private async Task<string?> ReadAsync(
        string subject, SmartAlertChannel channel, int failureCount, Func<Task<int>> read, CancellationToken cancellationToken)
    {
        try
        {
            var count = await read();
            logger.LogInformation("Akıllı Uyarılar: kanalın {Subject} okundu ({Count}). CompanyId={CompanyId}, Provider={Provider}",
                subject, count, channel.CompanyId, channel.ProviderCode);
            return null;
        }
        catch (Exception ex)
        {
            // API kapanırken kesilen okuma kanalın hatası değildir; durum yazılmaz, sonraki turda sürer. Kanalın zaman aşımı da
            // iptal istisnasıyla gelebildiği için istisnanın tipine değil isteğe bakılır.
            cancellationToken.ThrowIfCancellationRequested();

            logger.LogWarning(ex, "Akıllı Uyarılar: kanalın {Subject} okunamadı. CompanyId={CompanyId}, Provider={Provider}",
                subject, channel.CompanyId, channel.ProviderCode);
            if (failureCount == 0)
                await WriteLogAsync($"{channel.Name} {subject} okunamadı (CompanyExtensionId={channel.CompanyExtensionId}): {ex.GetType().Name}: {ex.Message}");

            // Sağlayıcının hatası teknik ve çoğu zaman İngilizcedir; ekrana bizim mesajımız, nedeni günlüğe yazılır.
            return $"{channel.Name} {subject} okunamadı; kısa süre sonra yeniden denenir. Sürerse Eklentiler sayfasından bağlantıyı test edin.";
        }
    }

    /// <summary>Okuma hatasının nedeni sistem günlüğüne (dbo.AppLogs) yazılır; yazılamaması kontrolü durdurmaz.</summary>
    private async Task WriteLogAsync(string message)
    {
        try
        {
            await logService.LogWarningAsync(message, LogSource, "-", "-", "-", "-");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Akıllı Uyarılar: okuma hatası günlüğe yazılamadı.");
        }
    }

    private async Task UpdateSourceAsync(Guid sourceId, Action<SmartAlertSource> update)
    {
        var source = await sourceRepository.GetSingleAsync(s => s.Id == sourceId);
        update(source);
        source.UpdatedDate = DateTime.UtcNow;
        await sourceRepository.SaveChangesAsync();
    }

    private async Task DeleteOldRecordsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await orderRepository.DeleteOlderThanAsync(companyId, now - OrderRetention, cancellationToken);

        var resolvedBefore = now - ResolvedAlertRetention;
        await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate < resolvedBefore).ExecuteDeleteAsync(cancellationToken);
    }

    private SmartAlertSourceState ToState(SmartAlertSource source, SmartAlertChannel channel, SmartAlertCheckOptions options)
    {
        var hasProducts = productReader.IsSupported(channel.ProviderCode);
        return new SmartAlertSourceState(
            source.CompanyExtensionId,
            channel.Name,
            hasProducts,
            SmartAlertChannels.Get(channel.ProviderCode).HasShipDeadline,
            source.OrdersCoveredFrom,
            IsFresh(source.LastOrderSuccessDate, options.OrderIntervalMinutes),
            SmartAlertReadWindow.IsCatchingUp(channel, source, DateTime.UtcNow),
            hasProducts && IsFresh(source.LastProductSuccessDate, options.ProductIntervalMinutes),
            source.OrderFailureCount,
            source.LastOrderSuccessDate);
    }

    /// <summary>Başarısız ürün okuması bir saat beklemez, sipariş aralığıyla yeniden denenir.</summary>
    private static int ProductIntervalMinutes(SmartAlertSource source, SmartAlertCheckOptions options)
        => source.ProductFailureCount > 0 ? Math.Min(options.OrderIntervalMinutes, options.ProductIntervalMinutes) : options.ProductIntervalMinutes;

    private static bool IsDue(DateTime? lastRunDate, int intervalMinutes)
        => lastRunDate is not { } last || last.AddMinutes(intervalMinutes) - DueTolerance <= DateTime.UtcNow;

    private static bool IsFresh(DateTime? lastSuccessDate, int intervalMinutes)
        => lastSuccessDate is { } last && last.AddMinutes(intervalMinutes * StaleIntervalCount) >= DateTime.UtcNow;
}
