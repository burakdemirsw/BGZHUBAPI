using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.OperatorRequest;

/// <inheritdoc />
public sealed class StorefrontOperatorRequestService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontPushNotifier pushNotifier,
    IStorefrontChatNotifier chatNotifier) : IStorefrontOperatorRequestService
{
    private const int MaxReasonLength = 300;

    /// <summary>Beklerken yeniden isteyen ziyaretçi için mağazaya en sık bu aralıkla hatırlatılır.</summary>
    private static readonly TimeSpan ReminderInterval = TimeSpan.FromHours(1);

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget) => widget.IsOperatorRequestEnabled;

    /// <inheritdoc />
    public bool IsPhoneRequired(StorefrontWidget widget, StorefrontChatSession session)
        => StorefrontPhoneRequestRules.IsRequiredForOperator(widget, session);

    /// <inheritdoc />
    public StorefrontOperatorRequestCard? Offer(StorefrontWidget widget, StorefrontChatSession session, string? reason)
    {
        if (session.OperatorRequestedDate is not null)
            return null;

        session.OperatorRequestReason = ReadReason(reason);
        return new StorefrontOperatorRequestCard(session.OperatorRequestReason, IsSent: false, IsPhoneRequired(widget, session));
    }

    /// <inheritdoc />
    public async Task<StorefrontOperatorRequestStatus> SendAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? reason, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var isReminder = session.OperatorRequestedDate is not null;
        // Yeniden soran müşteriye asistan zaten "iletildi" der; bekleyen idare etme mesajı hemen ardından aynı şeyi söylemesin,
        // süre baştan sayılır. Yazılmış mesaj aynı talepte yeniden kurulmaz.
        if (!isReminder || session.OperatorWaitMessageDate is not null)
            session.OperatorWaitMessageDate = StorefrontOperatorWaitRules.GetDueDate(widget, now);
        if (isReminder && session.OperatorNotifiedDate is { } notified && now - notified < ReminderInterval)
            return StorefrontOperatorRequestStatus.AlreadyNotified;

        session.OperatorRequestedDate ??= now;
        session.OperatorNotifiedDate = now;
        session.OperatorRequestReason = ReadReason(reason) ?? session.OperatorRequestReason;
        session.UpdatedDate = now;
        await sessionRepository.SaveChangesAsync();

        // İstek kaydedildi: ziyaretçi sayfayı kapatsa da haber gider. Sessize alınan sohbette de gider (ziyaretçi açıkça istedi).
        await pushNotifier.NotifyOperatorRequestedAsync(
            new StorefrontOperatorRequestPush(
                session.CompanyId,
                session.Id,
                session.VisitorName,
                StorefrontConversationRules.VisitorPhone(session.VisitorPhone ?? session.VerifiedPhone),
                session.OperatorRequestReason,
                isReminder),
            CancellationToken.None);
        await chatNotifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));
        return isReminder ? StorefrontOperatorRequestStatus.Reminded : StorefrontOperatorRequestStatus.Sent;
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.OperatorRequestUnavailable;
        // Widget bu hatada telefon formunu açar, ziyaretçi doldurunca isteği kendisi yineler.
        if (IsPhoneRequired(widget, session))
            throw StorefrontErrors.PhoneRequiredBeforeChat;

        var status = await SendAsync(widget, session, reason: null, cancellationToken);
        var text = status == StorefrontOperatorRequestStatus.AlreadyNotified
            ? "Talebiniz yetkiliye iletildi; cevabı buraya, bu sohbete yazacak."
            : "Talebinizi yetkiliye ilettim. Cevabı buraya, bu sohbete yazacak.";
        // Cevabın ne zaman geleceğine söz verilmez; mesai dışındaysa yalnız mesainin ne zaman başladığı söylenir.
        if (StorefrontWorkingHours.For(widget)?.GetInfo(DateTime.UtcNow) is { IsOpen: false, NextOpening: { } nextOpening })
            text += $" Şu anda mesai saatleri dışındayız; bir sonraki mesai: {nextOpening}.";
        return new StorefrontActionResult(text, new StorefrontOperatorRequestCard(session.OperatorRequestReason, IsSent: true));
    }

    /// <summary>Asistanın yazdığı konu tek satıra indirilir.</summary>
    private static string? ReadReason(string? value)
    {
        var text = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length == 0 ? null : text.Length <= MaxReasonLength ? text : text[..(MaxReasonLength - 1)] + "…";
    }
}
