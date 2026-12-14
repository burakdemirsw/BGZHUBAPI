using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Rules;
using SmartAlerts.Persistance.Context.Configurations;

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
    ILogger<SmartAlertCompanyChecker> logger)
{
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
        foreach (var source in sources.Where(s => channels[s.CompanyExtensionId].IsReady))
        {
            var channel = channels[source.CompanyExtensionId];
            if (IsDue(source.LastOrderRunDate, options.OrderIntervalMinutes))
            {
                var otherCodes = sources.Select(s => channels[s.CompanyExtensionId].ProviderCode).Where(code => code != channel.ProviderCode).ToList();
                await ReadOrdersAsync(source, channel, otherCodes, options, cancellationToken);
                hasRead = true;
            }
        }

        // Ürünler siparişlerden sonra okunur: yeni gelen sipariş satırları aynı turda ürünlere bağlanır.
        foreach (var source in sources.Where(s => channels[s.CompanyExtensionId].IsReady))
        {
            var channel = channels[source.CompanyExtensionId];
            if (productReader.IsSupported(channel.ProviderCode) && IsDue(source.LastProductRunDate, options.ProductIntervalMinutes))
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

    private async Task ReadOrdersAsync(
        SmartAlertSource source, SmartAlertChannel channel, List<string> otherCodes, SmartAlertCheckOptions options, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var window = SmartAlertReadWindow.For(source, SmartAlertChannels.Get(channel.ProviderCode), options.InitialLookbackDays, startedAt);
        var error = await ReadAsync("sipariş", channel, () => orderReader.ReadAsync(channel, window, otherCodes, cancellationToken));

        await UpdateSourceAsync(source.Id, s =>
        {
            s.LastOrderRunDate = startedAt;
            s.LastOrderError = error;
            s.OrderFailureCount = error is null ? 0 : s.OrderFailureCount + 1;
            if (error is null)
            {
                s.LastOrderSuccessDate = window.End;
                s.OrdersCoveredFrom = window.CoveredFrom;
            }
        });
    }

    private async Task ReadProductsAsync(
        SmartAlertSource source, SmartAlertChannel channel, SmartAlertCheckOptions options, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var linesSince = startedAt.AddDays(-SmartAlertRuleCatalog.MaxDays);
        var error = await ReadAsync("ürün", channel, () => productReader.ReadAsync(channel, options.MaxProductPages, linesSince, cancellationToken));

        await UpdateSourceAsync(source.Id, s =>
        {
            s.LastProductRunDate = startedAt;
            s.LastProductError = error;
            s.ProductFailureCount = error is null ? 0 : s.ProductFailureCount + 1;
            if (error is null)
                s.LastProductSuccessDate = DateTime.UtcNow;
        });
    }

    /// <summary>Okumayı çalıştırır; başarısızsa ekranda gösterilecek nedeni döner.</summary>
    private async Task<string?> ReadAsync(string subject, SmartAlertChannel channel, Func<Task<int>> read)
    {
        try
        {
            var count = await read();
            logger.LogInformation("Akıllı Uyarılar: {Count} {Subject} okundu. CompanyId={CompanyId}, Provider={Provider}",
                count, subject, channel.CompanyId, channel.ProviderCode);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Akıllı Uyarılar: {Subject} okunamadı. CompanyId={CompanyId}, Provider={Provider}",
                subject, channel.CompanyId, channel.ProviderCode);
            // Sağlayıcının ham hatası teknik ayrıntı taşıyabilir; ekrana yalnız bizim yazdığımız mesaj gider.
            return ex is AppException
                ? SmartAlertText.Shorten(ex.Message, SmartAlertColumnLengths.Error)
                : $"{channel.Name} cevap vermedi ya da bağlantı bilgileri geçersiz.";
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
            hasProducts && IsFresh(source.LastProductSuccessDate, options.ProductIntervalMinutes),
            source.OrderFailureCount,
            source.LastOrderSuccessDate);
    }

    private static bool IsDue(DateTime? lastRunDate, int intervalMinutes)
        => lastRunDate is not { } last || last.AddMinutes(intervalMinutes) - DueTolerance <= DateTime.UtcNow;

    private static bool IsFresh(DateTime? lastSuccessDate, int intervalMinutes)
        => lastSuccessDate is { } last && last.AddMinutes(intervalMinutes * StaleIntervalCount) >= DateTime.UtcNow;
}
