using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <inheritdoc />
/// <remarks>
/// Siparişin numarası sitenin satın alma bilgisinde sipariş numarası (<c>SiparisNo</c>) ya da iç numara (<c>ID</c>) olabilir;
/// kayıt ikisinden biriyle bulunur, sitenin bildirimi gelince sipariş numarasına çevrilir. Telefon, ürün ve KDV'li tutar
/// bildirimde olmadığından eşleşme burada yapılmaz: sipariş sıraya yazılır, <see cref="StorefrontOrderMatchService"/> bakar.
/// </remarks>
public class StorefrontAttributionService(
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    StorefrontOrderCheckQueue checkQueue,
    ILogger<StorefrontAttributionService> logger) : IStorefrontAttributionService
{
    /// <summary>Bir sohbetten en fazla bu kadar site siparişi kabul edilir: tarayıcıdan gelen sahte bildirim raporu şişirmesin.</summary>
    private const int MaxSiteOrdersPerSession = 10;
    /// <summary>Sohbetteki bağlantının kodu: SHA-256 özeti, küçük harf hex.</summary>
    private const int ChatCodeLength = 64;

    /// <inheritdoc />
    public async Task RecordSiteOrderAsync(StorefrontWidget widget, StorefrontSiteOrderRequest request, CancellationToken cancellationToken = default)
    {
        var number = StorefrontAttributionQueries.NormalizeOrderNumber(request.OrderNumber);
        var hash = SessionHash(request);
        if (number is null || hash is null)
            return;

        var sessionId = await sessionRepository
            .GetWhere(s => s.TokenHash == hash && s.WidgetId == widget.Id, tracking: false)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (sessionId is not { } id)
            return;

        var now = DateTime.UtcNow;
        var touch = await messageRepository
            .GetWhere(m => m.SessionId == id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor && m.CreatedDate <= now, tracking: false)
            .MaxAsync(m => (DateTime?)m.CreatedDate, cancellationToken);
        if (touch is not { } touchDate || touchDate < now.AddDays(-StorefrontAttributionCodes.WindowDays))
            return;
        if (await orderRepository.IsChatOrderAsync(widget.CompanyId, number, number, cancellationToken))
            return;

        var existing = await attributedRepository.FindOrderAsync(widget.CompanyId, number, number, cancellationToken);
        if (existing is not null)
        {
            // Telefonla / üyeyle kurulan eşleşme kesine döner; sohbet artık tarayıcının bildirdiği sohbettir.
            if (existing.MatchType == StorefrontAttributionCodes.MatchTypes.Site)
                return;
            existing.MatchType = StorefrontAttributionCodes.MatchTypes.Site;
            existing.SessionId = id;
            existing.WidgetId = widget.Id;
            existing.TouchDate = touchDate;
            existing.UpdatedDate = now;
            await SaveAsync(cancellationToken);
            // Alınan ürün bu sohbetin sepetine eklenmiş miydi, sipariş yeniden okunarak bakılır.
            await checkQueue.EnqueueAsync(widget.CompanyId, widget.CompanyExtensionId, existing.OrderNumber, existing.ExternalOrderId, null, cancellationToken);
            return;
        }

        var reported = await attributedRepository
            .GetWhere(a => a.SessionId == id && a.MatchType == StorefrontAttributionCodes.MatchTypes.Site, tracking: false)
            .CountAsync(cancellationToken);
        if (reported >= MaxSiteOrdersPerSession)
            return;

        await attributedRepository.AddAsync(new StorefrontAttributedOrder
        {
            Id = Guid.NewGuid(),
            CompanyId = widget.CompanyId,
            WidgetId = widget.Id,
            SessionId = id,
            MatchType = StorefrontAttributionCodes.MatchTypes.Site,
            OrderNumber = number,
            Amount = IsValidAmount(request.Amount) ? Math.Round(request.Amount!.Value, 2) : null,
            CurrencyCode = NormalizeCurrency(request.CurrencyCode),
            TouchDate = touchDate,
            CreatedDate = now,
            UpdatedDate = now,
        });
        await SaveAsync(cancellationToken);
        // Tutar ve durum siteden okunarak doğrulanır; sitenin bildirimi kurulu değilse tek yol budur.
        await checkQueue.EnqueueAsync(widget.CompanyId, widget.CompanyExtensionId, number, null, null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontOrderNoticeResult> ApplyOrderNoticeAsync(StorefrontOrderNotice notice, CancellationToken cancellationToken = default)
    {
        var number = StorefrontAttributionQueries.NormalizeOrderNumber(notice.OrderNumber);
        if (number is null)
            return new StorefrontOrderNoticeResult(false, "sipariş numarası yok.");
        var externalId = StorefrontAttributionQueries.NormalizeOrderNumber(notice.ExternalOrderId);

        // 0: misafir siparişi.
        var memberId = notice.MemberId?.Trim() is { Length: > 0 and <= StorefrontAttributedOrderConfiguration.MaxOrderNumberLength } member && member != "0" ? member : null;

        var now = DateTime.UtcNow;
        var existing = await attributedRepository.FindOrderAsync(notice.CompanyId, number, externalId, cancellationToken);
        if (existing is not null)
        {
            existing.ExternalOrderId = externalId ?? existing.ExternalOrderId;
            // Tarayıcı iç numarayı bildirdiyse kayıt sipariş numarasına çevrilir (aynı numaralı başka kayıt yoksa).
            if (existing.OrderNumber != number && await attributedRepository.FindOrderAsync(notice.CompanyId, number, null, cancellationToken) is null)
                existing.OrderNumber = number;
            var hasAmount = IsValidAmount(notice.Amount);
            if (hasAmount)
            {
                existing.Amount = Math.Round(notice.Amount!.Value, 2);
                existing.CurrencyCode = null;
                existing.IsAmountConfirmed = true;
            }
            existing.ExternalStatusCode = notice.StatusCode ?? existing.ExternalStatusCode;
            existing.UpdatedDate = now;
            await SaveAsync(cancellationToken);
            // Bildirimde KDV'li tutar yoksa (Ticimax) siparişin tutarı siteden okunur; düzenlenen sipariş de böyle güncellenir.
            if (!hasAmount)
                await checkQueue.EnqueueAsync(notice.CompanyId, notice.CompanyExtensionId, number, externalId, memberId, cancellationToken);
            return new StorefrontOrderNoticeResult(true, "sohbetten gelen sipariş güncellendi.");
        }

        if (!notice.IsCreated)
            return new StorefrontOrderNoticeResult(false, "sohbete bağlı sipariş değil.");
        if (!await widgetRepository
                .GetWhere(w => w.CompanyId == notice.CompanyId && w.CompanyExtensionId == notice.CompanyExtensionId, tracking: false)
                .AnyAsync(cancellationToken))
            return new StorefrontOrderNoticeResult(false, "sitenin sohbeti yok.");
        if (await orderRepository.IsChatOrderAsync(notice.CompanyId, number, externalId, cancellationToken))
            return new StorefrontOrderNoticeResult(false, "sohbette verilen sipariş.");

        await checkQueue.EnqueueAsync(notice.CompanyId, notice.CompanyExtensionId, number, externalId, memberId, cancellationToken);
        return new StorefrontOrderNoticeResult(true, "sohbetlerle karşılaştırılmak üzere sıraya alındı.");
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await attributedRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Aynı sipariş aynı anda iki yoldan geldi (tarayıcı + site bildirimi); ilk kayıt geçerlidir.
            logger.LogInformation(ex, "Sohbetten gelen sipariş kaydı zaten vardı.");
        }
    }

    /// <summary>
    /// Oturumun TokenHash'i: token verildiyse özeti, yoksa sohbetteki bağlantıdan gelen kod (zaten özettir). Kod token'ı
    /// vermez; sohbeti açmaya yaramaz, yalnız siparişi sohbete bağlar.
    /// </summary>
    private static string? SessionHash(StorefrontSiteOrderRequest request)
    {
        var token = request.SessionToken?.Trim();
        if (!string.IsNullOrEmpty(token))
            return StorefrontTokens.Hash(token);
        var code = request.ChatCode?.Trim();
        return code is { Length: ChatCodeLength } && code.All(char.IsAsciiHexDigitLower) ? code : null;
    }

    private static bool IsValidAmount(decimal? amount) => amount is >= 0 and <= StorefrontAttributionQueries.MaxAmount;

    private static string? NormalizeCurrency(string? value)
    {
        var text = value?.Trim().ToUpperInvariant();
        return text is { Length: StorefrontAttributedOrderConfiguration.MaxCurrencyLength } && text.All(char.IsAsciiLetterUpper) ? text : null;
    }
}
