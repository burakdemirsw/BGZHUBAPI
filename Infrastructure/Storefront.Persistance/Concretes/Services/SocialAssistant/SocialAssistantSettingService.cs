using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sosyal Medya AI Asistanı'nın ayarları. Kayıt yoksa varsayılanlar döner; ilk kayıtta açılır. Yönlendirmeler ve mesai saatleri
/// Web Sitesi AI Asistanı'nın kurallarıyla doğrulanır (aynı servisler).
/// </summary>
internal sealed class SocialAssistantSettingService(
    IStorefrontRepository<SocialAssistantSetting> settingRepository,
    IStorefrontRepository<SocialAssistantChannel> channelRepository,
    IStorefrontRepository<SocialAssistantBlockedAccount> blockedRepository,
    IStorefrontRepository<SocialAssistantConversation> stateRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontShortcutService shortcutService,
    StorefrontSourceFeatures sourceFeatures,
    IEnumerable<ISocialChannel> channels) : ISocialAssistantSettingService, ISocialAssistantChannelState
{
    /// <inheritdoc />
    public async Task<SocialAssistantSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        return await ToResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SocialAssistantSettingsResponse> SaveAsync(Guid userId, SaveSocialAssistantSettingsRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        if (!StorefrontCodes.AssistantModes.All.Contains(request.AssistantMode))
            throw SocialAssistantErrors.AssistantModeInvalid;
        if (request.ReplyDelaySeconds is < 0 or > SocialAssistantCodes.MaxReplyDelaySeconds)
            throw SocialAssistantErrors.ReplyDelayInvalid(SocialAssistantCodes.MaxReplyDelaySeconds);
        if (request.CriticalStock < 0)
            throw SocialAssistantErrors.CriticalStockInvalid;
        if (request.MaxAiCostPerChat is <= 0)
            throw SocialAssistantErrors.CostLimitInvalid;

        var footer = request.MessageFooter?.Trim();
        if (footer?.Length > SocialAssistantCodes.MaxMessageFooterLength)
            throw SocialAssistantErrors.MessageFooterTooLong(SocialAssistantCodes.MaxMessageFooterLength);

        string? domain = null;
        if (!string.IsNullOrWhiteSpace(request.SiteDomain))
            domain = StorefrontDomainRules.NormalizeDomain(request.SiteDomain) ?? throw SocialAssistantErrors.SiteDomainInvalid;

        if (request.CompanyExtensionId is { } siteId && (await GetSitesAsync(companyId, cancellationToken)).All(s => s.CompanyExtensionId != siteId))
            throw SocialAssistantErrors.ProductSiteInvalid;

        var features = request.Features;
        string? privacyUrl = null;
        if (features is not null)
        {
            if (!SocialAssistantCodes.RatingStyles.All.Contains(features.RatingStyle))
                throw SocialAssistantErrors.RatingStyleInvalid;
            privacyUrl = NormalizeHttpsUrl(features.PrivacyNoticeUrl);
        }

        var now = DateTime.UtcNow;
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new SocialAssistantSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        // Yönlendirmeler ve mesai saatleri Web Sitesi AI Asistanı'nın kurallarıyla doğrulanır (widget bellekte kurulur).
        var widget = SocialAssistantWidgets.Build(setting, domain);
        if (request.Shortcuts is { } shortcuts)
            shortcutService.Apply(widget, shortcuts);
        if (request.WorkingHours is { } workingHours)
            StorefrontWorkingHours.Apply(widget, workingHours);

        setting.CompanyExtensionId = request.CompanyExtensionId;
        setting.SiteDomain = domain;
        setting.AssistantMode = request.AssistantMode;
        setting.IsStorefrontKnowledgeShared = request.IsStorefrontKnowledgeShared;
        setting.CriticalStock = request.CriticalStock;
        setting.MessageFooter = string.IsNullOrEmpty(footer) ? null : footer;
        setting.MaxAiCostPerChat = request.MaxAiCostPerChat;
        setting.IsPhotoEnabled = request.IsPhotoEnabled;
        setting.IsVoiceEnabled = request.IsVoiceEnabled;
        setting.IsCombinationEnabled = request.IsCombinationEnabled;
        setting.IsOperatorRequestEnabled = request.IsOperatorRequestEnabled;
        setting.ReplyDelaySeconds = request.ReplyDelaySeconds;
        setting.ShortcutsJson = widget.ShortcutsJson;
        setting.IsWorkingHoursEnabled = widget.IsWorkingHoursEnabled;
        setting.WorkingHoursJson = widget.WorkingHoursJson;
        setting.OutOfHoursMessage = widget.OutOfHoursMessage;
        if (features is not null)
            await ApplyFeaturesAsync(setting, features, privacyUrl, cancellationToken);
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;
        await settingRepository.SaveChangesAsync();

        return await ToResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SocialAssistantChannelResponse> SetChannelAsync(Guid userId, SetSocialAssistantChannelRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        var (channel, account) = await FindAccountAsync(companyId, request.CompanyExtensionId, cancellationToken)
            ?? throw SocialAssistantErrors.ChannelNotFound;

        var now = DateTime.UtcNow;
        var row = await channelRepository.GetWhere(c => c.CompanyExtensionId == request.CompanyExtensionId).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            row = new SocialAssistantChannel
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CompanyExtensionId = request.CompanyExtensionId,
                ChannelCode = channel.ChannelCode,
                CreatedDate = now,
            };
            await channelRepository.AddAsync(row);
        }

        // Açıldığı andan önce gelen mesajlara cevap yazılmaz (eski yazışmalar AI açılınca cevaplanmaya başlamasın).
        if (request.IsAiEnabled && !row.IsAiEnabled)
            row.AiEnabledDate = now;
        row.IsAiEnabled = request.IsAiEnabled;
        row.LastUpdatedUserId = userId;
        row.UpdatedDate = now;
        await channelRepository.SaveChangesAsync();

        return new SocialAssistantChannelResponse(account.CompanyExtensionId, channel.ChannelCode, account.Name, account.IsConnected, row.IsAiEnabled, row.AiEnabledDate);
    }

    /// <summary>
    /// Özellikler yazılır. Onay istenecekse aydınlatma metni gerekir: burada yazılmadıysa Web Sitesi AI Asistanı'ndaki kullanılır.
    /// Ayrıntısı Web Sitesi AI Asistanı'nda eksik olan özellik de kaydedilir; ekran eksiği yazar, asistan o özelliği kullanmaz.
    /// </summary>
    private async Task ApplyFeaturesAsync(SocialAssistantSetting setting, SocialAssistantFeatures features, string? privacyUrl, CancellationToken cancellationToken)
    {
        if (features.IsPrivacyConsentRequired && privacyUrl is null)
        {
            var storefront = await SocialAssistantWidgets.FindStorefrontAsync(widgetRepository, setting, cancellationToken);
            if (storefront?.PrivacyNoticeUrl is null)
                throw SocialAssistantErrors.PrivacyNoticeRequired;
        }

        setting.IsDeliveryEstimateEnabled = features.IsDeliveryEstimateEnabled;
        setting.IsProductPairingEnabled = features.IsProductPairingEnabled;
        setting.IsLeadEnabled = features.IsLeadEnabled;
        setting.IsCouponEnabled = features.IsCouponEnabled;
        setting.IsStockAlertEnabled = features.IsStockAlertEnabled;
        setting.IsPriceAlertEnabled = features.IsPriceAlertEnabled;
        setting.IsSalesTrackingEnabled = features.IsSalesTrackingEnabled;
        setting.IsRatingEnabled = features.IsRatingEnabled;
        setting.RatingStyle = features.RatingStyle;
        setting.IsOrderReturnEnabled = features.IsOrderReturnEnabled;
        setting.IsOrderCancelEnabled = features.IsOrderCancelEnabled;
        setting.IsPhoneAsked = features.IsPhoneAsked;
        setting.IsPrivacyConsentRequired = features.IsPrivacyConsentRequired;
        setting.PrivacyNoticeUrl = privacyUrl;
        setting.IsAdvertSmsConsentAsked = features.IsAdvertSmsConsentAsked;
        setting.IsTryOnEnabled = features.IsTryOnEnabled;
        setting.IsComplaintRecordEnabled = features.IsComplaintRecordEnabled;
        setting.IsOrderEnabled = features.IsOrderEnabled;
        setting.IsAddToCartButtonsEnabled = features.IsAddToCartButtonsEnabled;
        setting.IsOrderButtonsEnabled = features.IsOrderButtonsEnabled;
        setting.IsChannelPhoneVerified = features.IsChannelPhoneVerified;
    }

    private static string? NormalizeHttpsUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
               && url.AbsoluteUri.Length <= SocialAssistantCodes.MaxPrivacyNoticeUrlLength
            ? url.AbsoluteUri
            : throw SocialAssistantErrors.PrivacyNoticeUrlInvalid;
    }

    /// <inheritdoc />
    public Task<bool> IsAiEnabledAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => channelRepository.GetWhere(c => c.CompanyExtensionId == companyExtensionId && c.IsAiEnabled, tracking: false).AnyAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialAssistantInfoItem>> GetCustomerInfoAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var state = await stateRepository.GetWhere(s => s.Id == conversationId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (state is null)
            return [];

        var items = new List<SocialAssistantInfoItem>();
        if (state.CustomerName is { } name)
            items.Add(new SocialAssistantInfoItem("Ad Soyad", name));
        if ((state.CustomerPhone ?? state.VerifiedPhone) is { } phone)
            items.Add(new SocialAssistantInfoItem("Telefon", StorefrontConversationRules.VisitorPhone(phone) ?? phone));
        if (state.VerifiedPhone is not null)
            items.Add(new SocialAssistantInfoItem("Telefon doğrulandı", "Evet"));
        if (state.PrivacyConsentDate is not null)
            items.Add(new SocialAssistantInfoItem("Aydınlatma metni", "Onayladı"));
        if (state.AdvertSmsConsentDate is not null)
            items.Add(new SocialAssistantInfoItem("Kampanya SMS'i", "İzin verdi"));
        if (state.RatingScore is { } score)
            items.Add(new SocialAssistantInfoItem("Müşterinin puanı", SocialAssistantRating.Describe(score)));
        return items;
    }

    // ────────────── Engelli hesaplar ──────────────

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialAssistantBlockedAccountResponse>> GetBlockedAccountsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        return await blockedRepository
            .GetWhere(b => b.CompanyId == companyId, tracking: false)
            .OrderByDescending(b => b.CreatedDate)
            .Select(b => new SocialAssistantBlockedAccountResponse(b.Id, b.ChannelCode, b.Username, b.Note, b.CreatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SocialAssistantBlockedAccountResponse> AddBlockedAccountAsync(
        Guid userId, AddSocialAssistantBlockedAccountRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        var channelCode = string.IsNullOrWhiteSpace(request.ChannelCode) ? SocialAssistantCodes.Channels.Instagram : request.ChannelCode.Trim().ToLowerInvariant();
        if (!SocialAssistantCodes.Channels.All.Contains(channelCode))
            throw SocialAssistantErrors.ChannelNotFound;
        var username = SocialAssistantUsernames.Normalize(request.Username) ?? throw SocialAssistantErrors.BlockedUsernameInvalid;
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note?.Length > SocialAssistantCodes.MaxBlockedNoteLength)
            throw SocialAssistantErrors.BlockedNoteTooLong(SocialAssistantCodes.MaxBlockedNoteLength);

        var existing = await blockedRepository
            .GetWhere(b => b.CompanyId == companyId && b.ChannelCode == channelCode && b.Username == username, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
            return new SocialAssistantBlockedAccountResponse(existing.Id, existing.ChannelCode, existing.Username, existing.Note, existing.CreatedDate);
        if (await blockedRepository.GetWhere(b => b.CompanyId == companyId, tracking: false).CountAsync(cancellationToken) >= SocialAssistantCodes.MaxBlockedAccounts)
            throw SocialAssistantErrors.BlockedLimitReached(SocialAssistantCodes.MaxBlockedAccounts);

        var now = DateTime.UtcNow;
        var row = new SocialAssistantBlockedAccount
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            ChannelCode = channelCode,
            Username = username,
            Note = note,
            CreatedUserId = userId,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await blockedRepository.AddAsync(row);
        await blockedRepository.SaveChangesAsync();
        return new SocialAssistantBlockedAccountResponse(row.Id, row.ChannelCode, row.Username, row.Note, row.CreatedDate);
    }

    /// <inheritdoc />
    public async Task RemoveBlockedAccountAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyAsync(userId, cancellationToken);
        var row = await blockedRepository.GetWhere(b => b.Id == id && b.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (row is null)
            return;
        blockedRepository.Remove(row);
        await blockedRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Web Sitesi AI Asistanı'nda hazır olanlar ve oradan kopyalanabilen bağlantılar / mesai saatleri. Kopyalanacaklar ürün sitesinin
    /// asistanından, site seçilmediyse (ürün satmayan firma) şirketin tek asistanından okunur.
    /// </summary>
    private async Task<SocialAssistantSharedSettings> DescribeSharedAsync(Guid companyId, StorefrontWidget? storefront, CancellationToken cancellationToken)
    {
        var source = storefront;
        if (source is null)
        {
            var widgets = await widgetRepository.GetWhere(w => w.CompanyId == companyId, tracking: false).Take(2).ToListAsync(cancellationToken);
            source = widgets.Count == 1 ? widgets[0] : null;
        }

        var shared = SocialAssistantWidgets.Describe(storefront);
        if (source is null)
            return shared;

        var links = shortcutService.GetSettings(source)
            .Where(s => s.Type == StorefrontCodes.ShortcutTypes.Link && !string.IsNullOrWhiteSpace(s.Url))
            .ToList();
        return shared with
        {
            StorefrontLinks = links.Count > 0 ? links : null,
            StorefrontWorkingHours = source.IsWorkingHoursEnabled || source.WorkingHoursJson is not null ? StorefrontWorkingHours.ToSettings(source) : null,
        };
    }

    private async Task<SocialAssistantSettingsResponse> ToResponseAsync(Guid companyId, SocialAssistantSetting? saved, CancellationToken cancellationToken)
    {
        var setting = saved ?? new SocialAssistantSetting { CompanyId = companyId };
        var storefrontDomain = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .Select(w => w.AllowedDomains)
            .FirstOrDefaultAsync(cancellationToken);
        var widget = SocialAssistantWidgets.Build(setting, setting.SiteDomain);
        var storefront = await SocialAssistantWidgets.FindStorefrontAsync(widgetRepository, setting, cancellationToken);

        return new SocialAssistantSettingsResponse(
            setting.CompanyExtensionId,
            setting.SiteDomain,
            setting.AssistantMode,
            setting.IsStorefrontKnowledgeShared,
            setting.CriticalStock,
            setting.MessageFooter,
            setting.MaxAiCostPerChat,
            setting.IsPhotoEnabled,
            setting.IsVoiceEnabled,
            setting.IsCombinationEnabled,
            setting.IsOperatorRequestEnabled,
            setting.ReplyDelaySeconds,
            StorefrontWorkingHours.ToSettings(widget),
            shortcutService.GetSettings(widget),
            await GetSitesAsync(companyId, cancellationToken),
            await GetChannelsAsync(companyId, cancellationToken),
            StorefrontDomainRules.Split(storefrontDomain).FirstOrDefault(),
            saved is not null,
            setting.CompanyExtensionId is null ? null : await shortcutService.GetOrderTrackingUrlAsync(widget, cancellationToken),
            new SocialAssistantFeatures(
                setting.IsDeliveryEstimateEnabled,
                setting.IsProductPairingEnabled,
                setting.IsLeadEnabled,
                setting.IsCouponEnabled,
                setting.IsStockAlertEnabled,
                setting.IsPriceAlertEnabled,
                setting.IsSalesTrackingEnabled,
                setting.IsRatingEnabled,
                setting.RatingStyle,
                setting.IsOrderReturnEnabled,
                setting.IsOrderCancelEnabled,
                setting.IsPhoneAsked,
                setting.IsPrivacyConsentRequired,
                setting.PrivacyNoticeUrl,
                setting.IsAdvertSmsConsentAsked,
                setting.IsTryOnEnabled,
                setting.IsComplaintRecordEnabled,
                setting.IsOrderEnabled,
                setting.IsAddToCartButtonsEnabled,
                setting.IsOrderButtonsEnabled,
                setting.IsChannelPhoneVerified),
            await DescribeSharedAsync(companyId, storefront, cancellationToken));
    }

    /// <summary>Ürünleri okunabilen, şirkette açık siteler.</summary>
    private async Task<IReadOnlyList<SocialAssistantSiteOption>> GetSitesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var platforms = sourceFeatures.DescribePlatforms();
        return (await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.WithCatalog, cancellationToken))
            .Where(s => s.IsEnabled)
            .Select(s => new SocialAssistantSiteOption(
                s.CompanyExtensionId, s.Code, s.Name,
                platforms.Any(p => p.CanUseCombinations && string.Equals(p.Code, s.Code, StringComparison.OrdinalIgnoreCase))))
            .ToList();
    }

    private async Task<IReadOnlyList<SocialAssistantChannelResponse>> GetChannelsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var rows = await channelRepository.GetWhere(c => c.CompanyId == companyId, tracking: false).ToListAsync(cancellationToken);
        var result = new List<SocialAssistantChannelResponse>();
        foreach (var channel in channels)
        {
            foreach (var account in await channel.GetAccountsAsync(companyId, cancellationToken))
            {
                var row = rows.FirstOrDefault(r => r.CompanyExtensionId == account.CompanyExtensionId);
                result.Add(new SocialAssistantChannelResponse(
                    account.CompanyExtensionId, channel.ChannelCode, account.Name, account.IsConnected, row?.IsAiEnabled ?? false, row?.AiEnabledDate));
            }
        }
        return result;
    }

    private async Task<(ISocialChannel Channel, SocialChannelAccount Account)?> FindAccountAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        foreach (var channel in channels)
        {
            var account = (await channel.GetAccountsAsync(companyId, cancellationToken)).FirstOrDefault(a => a.CompanyExtensionId == companyExtensionId);
            if (account is not null)
                return (channel, account);
        }
        return null;
    }

    private async Task<Guid> ResolveCompanyAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
}
