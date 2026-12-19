using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Coupon;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sohbetten siparişin oturumu. Sepet, müşteri ve sipariş Web Sitesi AI Asistanı'nın kayıtlarıdır ve bir sohbet oturumuna bağlıdır:
/// sosyal medya konuşmasının oturumu konuşmanın kimliğiyle, sitenin asistanına bağlı açılır (ChannelCode dolu). Mesajı yoktur
/// (mesajlar kanaldadır), Sohbetler'de site sohbeti olarak listelenmez, sitedeki pencereden açılamaz (anahtarı kimseye verilmez).
/// </summary>
internal sealed class SocialAssistantOrderSessions(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCouponOffer> offerRepository,
    StorefrontCouponSource couponSource,
    ILogger<SocialAssistantOrderSessions> logger)
{
    /// <summary>Konuşmanın kayıtlı oturumu varsa (daha önce sepete ürün eklendiyse) cevap onunla çalışır.</summary>
    public async Task AttachAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (turn.HasStoredSession)
            return;

        var conversationId = turn.Request.Thread.ConversationId;
        var stored = await sessionRepository
            .GetWhere(s => s.Id == conversationId && s.CompanyId == turn.Request.Thread.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);
        if (stored is not null)
            turn.UseStoredSession(stored);
    }

    /// <summary>Oturum yoksa açılır (ilk ürün sepete eklenirken); müşteriye verilmiş kupon siparişte geçsin diye oturuma da yazılır.</summary>
    public async Task EnsureAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (turn.HasStoredSession)
            return;
        if (turn.Request.StorefrontWidgetId is not { } widgetId)
            throw new InvalidOperationException("Sohbetten sipariş için sitenin Web Sitesi AI Asistanı gerekir.");

        var now = DateTime.UtcNow;
        var current = turn.Session;
        var stored = new StorefrontChatSession
        {
            Id = current.Id,
            CompanyId = current.CompanyId,
            WidgetId = widgetId,
            ChannelCode = turn.State.ChannelCode,
            // Oturum sitedeki pencereden açılmaz: anahtarı üretilir, kimseye verilmez.
            TokenHash = Convert.ToHexString(SHA256.HashData(RandomNumberGenerator.GetBytes(32))).ToLowerInvariant(),
            LastActivityDate = now,
            ExpireDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await sessionRepository.AddAsync(stored);
        try
        {
            await sessionRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Aynı konuşmanın iki cevabı aynı anda açtı: ötekinin kaydı kullanılır.
            logger.LogWarning(ex, "Sosyal medya sipariş oturumu aynı anda açıldı. Conversation={ConversationId}", current.Id);
            sessionRepository.Remove(stored);
            stored = await sessionRepository.GetWhere(s => s.Id == current.Id).FirstAsync(cancellationToken);
        }

        turn.UseStoredSession(stored);
        await SyncCouponAsync(turn, cancellationToken);
    }

    /// <summary>
    /// Sosyal medyada verilen kupon yazışmanın durumundadır; sipariş özetinde indirim oturumun kupon kaydından hesaplanır. Kupon
    /// siteden okunamazsa yazılmaz (indirim özete girmez, müşteri sitede kodu girebilir). Kupon oturum açıldıktan sonra da verilebildiği
    /// için sipariş adımlarından önce yeniden bakılır; yazılmışsa bir şey yapmaz.
    /// </summary>
    public async Task SyncCouponAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var widget = turn.Widget;
        if (!turn.HasStoredSession || turn.State.CouponCode is not { Length: > 0 } code)
            return;

        try
        {
            var sessionId = turn.Session.Id;
            if (await offerRepository.GetWhere(o => o.SessionId == sessionId && o.Code == code, tracking: false).AnyAsync(cancellationToken))
                return;

            var coupon = await couponSource.FindCachedAsync(widget.CompanyId, widget.CompanyExtensionId, code, cancellationToken);
            if (coupon is null || StorefrontCouponRules.ReadValue(coupon.DiscountValue, widget.CouponDiscountType) is not { } value)
                return;

            var now = DateTime.UtcNow;
            var offer = new StorefrontCouponOffer
            {
                Id = Guid.NewGuid(),
                CompanyId = widget.CompanyId,
                SessionId = sessionId,
                Code = code,
                DiscountType = value.Type,
                DiscountText = value.Text,
                ReasonCode = StorefrontCodes.CouponReasons.Undecided,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await offerRepository.AddAsync(offer);
            try
            {
                await offerRepository.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                offerRepository.Remove(offer);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sosyal medya kuponu sipariş oturumuna yazılamadı. Conversation={ConversationId}, Code={Code}", turn.Session.Id, code);
        }
    }
}
