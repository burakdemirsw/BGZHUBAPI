using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Lead;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.Lead;

/// <inheritdoc />
public sealed class StorefrontLeadService(
    IStorefrontRepository<StorefrontLead> leadRepository,
    IStorefrontPushNotifier pushNotifier) : IStorefrontLeadService
{
    /// <summary>Aynı sohbetten farklı konularda bırakılabilecek en fazla talep.</summary>
    private const int MaxLeadsPerSession = 3;

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget) => widget.IsLeadFormEnabled;

    /// <inheritdoc />
    public StorefrontLeadFormCard CreateForm(StorefrontChatSession session, string? topic)
        => new(ReadTopic(topic), session.VisitorName, MaskedPhone(SessionPhone(session)), IsSent: false);

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, StorefrontClientContext client,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.LeadFormUnavailable;

        var lead = ReadForm(session, request, client);
        if (await leadRepository.GetWhere(l => l.SessionId == session.Id, tracking: false).CountAsync(cancellationToken) >= MaxLeadsPerSession)
            throw StorefrontErrors.LeadLimitReached;

        await leadRepository.AddAsync(lead);
        // Panelde sohbetin kimin olduğu görünsün; sohbette daha önce yazılan bilgi değişmez.
        session.VisitorName ??= lead.FullName;
        session.VisitorPhone ??= lead.Phone;
        await leadRepository.SaveChangesAsync();

        // Talep kaydedildi: ziyaretçi sayfayı kapatsa da haber gider.
        await pushNotifier.NotifyLeadCreatedAsync(
            new StorefrontLeadPush(
                lead.CompanyId, lead.Id, lead.FullName, StorefrontConversationRules.VisitorPhone(lead.Phone), lead.Topic, lead.PreferredTime),
            CancellationToken.None);

        return new StorefrontActionResult(
            SentText(widget),
            new StorefrontLeadFormCard(lead.Topic, FullName: null, MaskedPhone(lead.Phone), IsSent: true));
    }

    private static StorefrontLead ReadForm(StorefrontChatSession session, StorefrontChatActionRequest request, StorefrontClientContext client)
    {
        var input = request.Lead ?? new StorefrontLeadInput();
        var now = DateTime.UtcNow;
        return new StorefrontLead
        {
            Id = Guid.NewGuid(),
            CompanyId = session.CompanyId,
            SessionId = session.Id,
            FullName = StorefrontContactRules.OptionalFullName(input.FullName) ?? session.VisitorName ?? throw StorefrontErrors.FieldRequired("Ad Soyad"),
            Phone = string.IsNullOrWhiteSpace(request.Phone) && SessionPhone(session) is { } known
                ? known
                : StorefrontContactRules.NormalizeMobile(request.Phone),
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : StorefrontContactRules.NormalizeEmail(input.Email),
            Topic = ReadTopic(input.Topic),
            Message = StorefrontContactRules.Optional(input.Message, "Açıklama", StorefrontLeadConfiguration.MaxMessageLength),
            PreferredTime = StorefrontContactRules.Optional(input.PreferredTime, "Size uygun zaman", StorefrontLeadConfiguration.MaxPreferredTimeLength),
            StatusCode = StorefrontCodes.LeadStatuses.New,
            CreatedIp = client.Ip,
            CreatedDate = now,
            UpdatedDate = now,
        };
    }

    /// <summary>Ne zaman aranacağına söz verilmez; mesai dışındaysa yalnız mesainin ne zaman başladığı söylenir.</summary>
    private static string SentText(StorefrontWidget widget)
    {
        const string text = "Talebinizi aldık. Ekibimiz sizinle iletişime geçecek.";
        return StorefrontWorkingHours.For(widget)?.GetInfo(DateTime.UtcNow) is { IsOpen: false, NextOpening: { } nextOpening }
            ? $"{text} Şu anda mesai saatleri dışındayız; bir sonraki mesai: {nextOpening}."
            : text;
    }

    /// <summary>Asistanın yazdığı konu tek satıra indirilir; uzunsa kısaltılır (ziyaretçiye hata gösterilmez).</summary>
    private static string? ReadTopic(string? value)
    {
        var text = StorefrontContactRules.Collapse(value);
        return text.Length == 0 ? null
            : text.Length <= StorefrontLeadConfiguration.MaxTopicLength ? text
            : text[..(StorefrontLeadConfiguration.MaxTopicLength - 1)] + "…";
    }

    private static string? SessionPhone(StorefrontChatSession session) => session.VerifiedPhone ?? session.VisitorPhone;

    private static string? MaskedPhone(string? phone) => string.IsNullOrEmpty(phone) ? null : StorefrontContactRules.MaskMobile(phone);
}
