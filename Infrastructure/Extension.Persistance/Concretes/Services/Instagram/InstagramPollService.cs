using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Instagram mesajlarını Graph API'den okur (webhook yerine): hesabın son değişen yazışmalarına bakar, kalınan yerden sonraki
/// mesajları webhook'la gelmiş gibi <see cref="InstagramConversationWriter"/> ile yazar. Aynı mesaj ikinci kez yazılmaz
/// (Sohbetler'den gönderilen cevabın kimliği de okunan mesajınkiyle aynıdır). Geri alınan mesaj okunarak anlaşılmaz.
/// </summary>
public sealed class InstagramPollService(
    IExtensionDefinitionRepository definitionRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IMarketplaceCredentialProvider credentialProvider,
    InstagramGraphClient graphClient,
    InstagramConversationWriter writer) : IInstagramPollService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetConnectionIdsAsync(CancellationToken cancellationToken = default)
    {
        if (await GetExtensionIdAsync(cancellationToken) is not { } extensionId)
            return [];

        var companyIds = await settingRepository
            .GetWhere(s => s.ExtensionId == extensionId && s.Key == InstagramCodes.SettingKeys.AccountId && s.Value != "", tracking: false)
            .Select(s => s.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return await companyExtensionRepository
            .GetWhere(ce => ce.ExtensionId == extensionId && ce.IsEnabled && companyIds.Contains(ce.CompanyId), tracking: false)
            .Select(ce => ce.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> PollAsync(Guid companyExtensionId, InstagramPollLimits limits, CancellationToken cancellationToken = default)
    {
        var connection = await companyExtensionRepository
            .GetWhere(ce => ce.Id == companyExtensionId && ce.IsEnabled, tracking: false)
            .Select(ce => new { ce.CompanyId, ce.ExtensionId })
            .FirstOrDefaultAsync(cancellationToken);
        if (connection is null)
            return 0;

        var settings = await settingRepository
            .GetWhere(s => s.CompanyId == connection.CompanyId && s.ExtensionId == connection.ExtensionId
                && (s.Key == InstagramCodes.SettingKeys.AccountId || s.Key == InstagramCodes.SettingKeys.PolledUntil))
            .ToListAsync(cancellationToken);
        var accountId = settings.FirstOrDefault(s => s.Key == InstagramCodes.SettingKeys.AccountId)?.Value.Trim();
        var credentials = await credentialProvider.GetCredentialsAsync(connection.CompanyId, InstagramCodes.ProviderCode, cancellationToken);
        if (string.IsNullOrEmpty(accountId) || credentials.Get(InstagramCodes.SettingKeys.AccessToken) is not { } accessToken)
            return 0;

        var mark = settings.FirstOrDefault(s => s.Key == InstagramCodes.SettingKeys.PolledUntil);
        var polledUntil = ParseMark(mark?.Value) ?? DateTime.UtcNow - limits.InitialLookback;
        var from = polledUntil - limits.Overlap;

        var target = new InstagramConnection(connection.CompanyId, companyExtensionId);
        var changed = new HashSet<Guid>();
        var written = 0;
        var newMark = polledUntil;
        try
        {
            var threads = await graphClient.GetThreadsAsync(accessToken, accountId, limits.MaxThreads, cancellationToken);
            foreach (var thread in threads.Where(t => t.UpdatedDate > from))
            {
                var messages = await graphClient.GetThreadMessagesAsync(accessToken, thread.Id, limits.MessagesPerThread, cancellationToken);
                var reactions = await graphClient.GetThreadReactionsAsync(accessToken, thread.Id, limits.MessagesPerThread, cancellationToken);
                // Kalınan yerden eski mesaj eklenmez (ilk okumada geçmiş alınmaz); yazılmışsa tepkisi / düzenlemesi güncellenir.
                foreach (var message in messages.OrderBy(m => m.CreatedDate))
                {
                    if (ToIncoming(message, accountId, reactions) is { } incoming
                        && await writer.ApplyAsync(target, accountId, incoming, cancellationToken, allowInsert: message.CreatedDate > from) is { } conversationId)
                    {
                        changed.Add(conversationId);
                        written++;
                    }
                }

                if (thread.UpdatedDate > newMark)
                    newMark = thread.UpdatedDate;
            }
        }
        finally
        {
            writer.NotifyChanged(changed);
        }

        await SaveMarkAsync(mark, connection.CompanyId, connection.ExtensionId, newMark, cancellationToken);
        return written;
    }

    /// <summary>
    /// Okunan mesaj, webhook'taki biçimiyle; kişiyle ilgisi yoksa ya da boşsa (metni, eki yok) null. İçeriği verilmeyen mesaj
    /// "desteklenmiyor" ekiyle yazılır. Tepki kişininkidir (hesabın kendi tepkisi sayılmaz); tepkiler okunamadıysa bilinmiyor.
    /// </summary>
    private static InstagramIncomingMessage? ToIncoming(
        InstagramThreadMessage message, string accountId, IReadOnlyDictionary<string, IReadOnlyList<InstagramMessageReaction>>? reactions)
    {
        var isFromAccount = message.FromId == accountId;
        var customerId = isFromAccount ? message.ToId : message.FromId;
        if (customerId is null || customerId == accountId)
            return null;

        var attachments = message.Attachments;
        if (message.Text.Length == 0 && attachments.Count == 0)
        {
            if (!message.IsUnsupported)
                return null;
            attachments = [new InstagramAttachment(InstagramCodes.AttachmentTypes.Unsupported)];
        }

        string? reaction = null;
        if (reactions is not null)
            reaction = reactions.TryGetValue(message.Id, out var list) ? list.FirstOrDefault(r => r.UserId != accountId)?.Emoji ?? string.Empty : string.Empty;

        return new InstagramIncomingMessage(message.Id, customerId, isFromAccount, IsDeleted: false, message.Text, attachments, message.CreatedDate)
        {
            Reaction = reaction,
        };
    }

    private static DateTime? ParseMark(string? value)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;

    /// <summary>
    /// Kalınan yer ayar olarak doğrudan yazılır, eklenti servisinden geçmez: oradan geçen değişiklik bağlantı testini sıfırlar.
    /// </summary>
    private async Task SaveMarkAsync(CompanyExtensionSetting? mark, Guid companyId, Guid extensionId, DateTime value, CancellationToken cancellationToken)
    {
        var text = value.ToString("O", CultureInfo.InvariantCulture);
        var now = DateTime.UtcNow;
        if (mark is null)
        {
            await settingRepository.AddAsync(new CompanyExtensionSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ExtensionId = extensionId,
                Key = InstagramCodes.SettingKeys.PolledUntil,
                Value = text,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        else if (mark.Value != text)
        {
            mark.Value = text;
            mark.UpdatedDate = now;
        }
        else
        {
            return;
        }

        await settingRepository.SaveChangesAsync();
    }

    private async Task<Guid?> GetExtensionIdAsync(CancellationToken cancellationToken)
        => await definitionRepository
            .GetWhere(d => d.Code.ToLower() == InstagramCodes.ProviderCode, tracking: false)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);
}

/// <summary>
/// Instagram mesajlarını okuyan zamanlanmış iş (dbo.BackgroundJobs: INSTAGRAM_MESSAGE_POLL). Meta uygulaması geliştirme
/// modundayken webhook gelmediği için açıldı; uygulama yayına alınıp webhook gelince Yönetim → Servisler'den kapatılır.
/// Her bağlantı kendi scope'unda okunur; birinin hatası diğerlerini durdurmaz.
/// </summary>
public sealed class InstagramMessagePollJob(
    IServiceScopeFactory scopeFactory,
    IInstagramPollService pollService,
    IBackgroundJobService backgroundJobService,
    IOptions<InstagramPollOptions> options,
    ILogger<InstagramMessagePollJob> logger) : IScheduledJob
{
    private readonly InstagramPollOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.InstagramMessagePoll,
        "Instagram mesajlarını okuma",
        "Instagram'a gelen mesajları API'den okuyup Sohbetler'e yazar. Meta uygulaması yayına alınıp bildirim (webhook) gelince kapatılır.",
        _defaults.Enabled,
        _defaults.PollSeconds,
        1,
        _defaults.LockMinutes * 60,
        [
            BackgroundJobSettingSeed.Int(nameof(InstagramPollOptions.MaxThreadsPerRun), "Okuma başına yazışma", "Bir okumada bakılan en son değişen yazışma sayısı.", _defaults.MaxThreadsPerRun, 1, 100),
            BackgroundJobSettingSeed.Int(nameof(InstagramPollOptions.MessagesPerThread), "Yazışma başına mesaj", "Değişen yazışmada okunan en son mesaj sayısı.", _defaults.MessagesPerThread, 1, 100),
            BackgroundJobSettingSeed.Int(nameof(InstagramPollOptions.InitialLookbackMinutes), "İlk okumada geriye bakma (dk)", "Hesap ilk kez okunurken bu süreden eski mesajlar alınmaz.", _defaults.InitialLookbackMinutes, 0, 10080),
            BackgroundJobSettingSeed.Int(nameof(InstagramPollOptions.OverlapMinutes), "Örtüşme (dk)", "Okuma kalınan yerden bu kadar geriden başlar; sınırdaki mesaj kaçmaz.", _defaults.OverlapMinutes, 0, 1440),
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.InstagramMessagePoll, _defaults, cancellationToken);
        var limits = new InstagramPollLimits(
            settings.MaxThreadsPerRun,
            settings.MessagesPerThread,
            TimeSpan.FromMinutes(settings.InitialLookbackMinutes),
            TimeSpan.FromMinutes(settings.OverlapMinutes));

        var written = 0;
        foreach (var connectionId in await pollService.GetConnectionIdsAsync(cancellationToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                written += await scope.ServiceProvider.GetRequiredService<IInstagramPollService>().PollAsync(connectionId, limits, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Instagram mesajları okunamadı. CompanyExtensionId={CompanyExtensionId}", connectionId);
            }
        }

        return written;
    }
}
