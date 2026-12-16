using System;
using System.Linq;
using System.Text.RegularExpressions;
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
/// kayıt ikisinden biriyle bulunur, sitenin bildirimi gelince sipariş numarasına çevrilir.
/// </remarks>
public partial class StorefrontAttributionService(
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontCustomerSource> customerSourceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    ILogger<StorefrontAttributionService> logger) : IStorefrontAttributionService
{
    /// <summary>Bir sohbetten en fazla bu kadar site siparişi kabul edilir: tarayıcıdan gelen sahte bildirim raporu şişirmesin.</summary>
    private const int MaxSiteOrdersPerSession = 10;
    private const decimal MaxAmount = 10_000_000m;
    /// <summary>Sohbetteki bağlantının kodu: SHA-256 özeti, küçük harf hex.</summary>
    private const int ChatCodeLength = 64;

    /// <inheritdoc />
    public async Task RecordSiteOrderAsync(StorefrontWidget widget, StorefrontSiteOrderRequest request, CancellationToken cancellationToken = default)
    {
        var number = NormalizeOrderNumber(request.OrderNumber);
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
        if (await IsChatOrderAsync(widget.CompanyId, number, number, cancellationToken))
            return;

        var existing = await FindAsync(widget.CompanyId, number, number, cancellationToken);
        if (existing is not null)
        {
            // Üye eşleşmesi kesine döner; sohbet artık tarayıcının bildirdiği sohbettir.
            if (existing.MatchType == StorefrontAttributionCodes.MatchTypes.Site)
                return;
            existing.MatchType = StorefrontAttributionCodes.MatchTypes.Site;
            existing.SessionId = id;
            existing.WidgetId = widget.Id;
            existing.TouchDate = touchDate;
            existing.UpdatedDate = now;
            await SaveAsync(cancellationToken);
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
            Amount = request.Amount is >= 0 and <= MaxAmount ? Math.Round(request.Amount.Value, 2) : null,
            CurrencyCode = NormalizeCurrency(request.CurrencyCode),
            TouchDate = touchDate,
            CreatedDate = now,
            UpdatedDate = now,
        });
        await SaveAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontOrderNoticeResult> ApplyOrderNoticeAsync(StorefrontOrderNotice notice, CancellationToken cancellationToken = default)
    {
        var number = NormalizeOrderNumber(notice.OrderNumber);
        if (number is null)
            return new StorefrontOrderNoticeResult(false, "sipariş numarası yok.");
        var externalId = NormalizeOrderNumber(notice.ExternalOrderId);

        var now = DateTime.UtcNow;
        var existing = await FindAsync(notice.CompanyId, number, externalId, cancellationToken);
        if (existing is not null)
        {
            existing.ExternalOrderId = externalId ?? existing.ExternalOrderId;
            // Tarayıcı iç numarayı bildirdiyse kayıt sipariş numarasına çevrilir (aynı numaralı başka kayıt yoksa).
            if (existing.OrderNumber != number && await FindAsync(notice.CompanyId, number, null, cancellationToken) is null)
                existing.OrderNumber = number;
            if (notice.Amount is >= 0 and <= MaxAmount)
            {
                existing.Amount = Math.Round(notice.Amount.Value, 2);
                existing.CurrencyCode = null;
                existing.IsAmountConfirmed = true;
            }
            existing.ExternalStatusCode = notice.StatusCode ?? existing.ExternalStatusCode;
            existing.UpdatedDate = now;
            await SaveAsync(cancellationToken);
            return new StorefrontOrderNoticeResult(true, "sohbetten gelen siparişin tutarı ve durumu güncellendi.");
        }

        if (!notice.IsCreated || string.IsNullOrEmpty(notice.MemberId) || notice.MemberId == "0")
            return new StorefrontOrderNoticeResult(false, "sohbete bağlı sipariş değil.");
        if (!await widgetRepository.GetWhere(w => w.CompanyId == notice.CompanyId, tracking: false).AnyAsync(cancellationToken))
            return new StorefrontOrderNoticeResult(false, "şirketin sohbeti yok.");
        if (await IsChatOrderAsync(notice.CompanyId, number, externalId, cancellationToken))
            return new StorefrontOrderNoticeResult(false, "sohbette verilen sipariş.");

        var match = await FindMemberTouchAsync(notice, now, cancellationToken);
        if (match is null)
            return new StorefrontOrderNoticeResult(false, "üye son 30 günde sohbet etmedi.");

        await attributedRepository.AddAsync(new StorefrontAttributedOrder
        {
            Id = Guid.NewGuid(),
            CompanyId = notice.CompanyId,
            WidgetId = match.WidgetId,
            SessionId = match.SessionId,
            MatchType = StorefrontAttributionCodes.MatchTypes.Member,
            OrderNumber = number,
            ExternalOrderId = externalId,
            Amount = notice.Amount is >= 0 and <= MaxAmount ? Math.Round(notice.Amount.Value, 2) : null,
            IsAmountConfirmed = notice.Amount is not null,
            ExternalStatusCode = notice.StatusCode,
            TouchDate = match.TouchDate,
            CreatedDate = now,
            UpdatedDate = now,
        });
        await SaveAsync(cancellationToken);
        return new StorefrontOrderNoticeResult(true, "üyenin sohbetine olası satış olarak bağlandı.");
    }

    private sealed record MemberTouch(Guid SessionId, Guid WidgetId, DateTime TouchDate);

    /// <summary>Üyenin son 30 günde yazdığı en son sohbet; üye, sohbette telefonla sitedeki üyeden tanınmış olmalı.</summary>
    private async Task<MemberTouch?> FindMemberTouchAsync(StorefrontOrderNotice notice, DateTime now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-StorefrontAttributionCodes.WindowDays);
        var memberId = notice.MemberId!;
        // Siparişlerin çoğunda üye sohbette tanınmamıştır; mesajlara hiç inilmez (sitede günde binlerce sipariş bildirimi gelir).
        var customerIds = await customerSourceRepository
            .GetWhere(c => c.CompanyExtensionId == notice.CompanyExtensionId && c.ExternalCustomerId == memberId, tracking: false)
            .Select(c => c.CustomerId)
            .ToListAsync(cancellationToken);
        if (customerIds.Count == 0)
            return null;

        var sessions = sessionRepository.GetWhere(
            s => s.CompanyId == notice.CompanyId && s.CustomerId != null && customerIds.Contains(s.CustomerId.Value), tracking: false);

        return await messageRepository
            .GetWhere(m => m.RoleCode == StorefrontCodes.MessageRoles.Visitor && m.CreatedDate >= since && m.CreatedDate <= now, tracking: false)
            .Join(sessions, m => m.SessionId, s => s.Id, (m, s) => new { s.Id, s.WidgetId, m.CreatedDate })
            .OrderByDescending(x => x.CreatedDate)
            .Select(x => new MemberTouch(x.Id, x.WidgetId, x.CreatedDate))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private Task<StorefrontAttributedOrder?> FindAsync(Guid companyId, string number, string? externalId, CancellationToken cancellationToken)
        => attributedRepository
            .GetWhere(a => a.CompanyId == companyId
                && (a.OrderNumber == number || a.ExternalOrderId == number
                    || (externalId != null && (a.OrderNumber == externalId || a.ExternalOrderId == externalId))))
            .OrderBy(a => a.MatchType == StorefrontAttributionCodes.MatchTypes.Site ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Sohbette verilen sipariş "sohbette verilen" olarak ayrı sayılır.</summary>
    private Task<bool> IsChatOrderAsync(Guid companyId, string number, string? externalId, CancellationToken cancellationToken)
        => orderRepository
            .GetWhere(o => o.CompanyId == companyId
                && (o.ExternalOrderNumber == number || o.ExternalOrderId == number
                    || (externalId != null && (o.ExternalOrderNumber == externalId || o.ExternalOrderId == externalId))), tracking: false)
            .AnyAsync(cancellationToken);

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

    /// <summary>Boşluksuz harf, rakam ve - _ . / #; en fazla 64 karakter. Uymayan numara bildirimi atlanır.</summary>
    private static string? NormalizeOrderNumber(string? value)
    {
        var text = value?.Trim();
        return !string.IsNullOrEmpty(text) && text.Length <= StorefrontAttributedOrderConfiguration.MaxOrderNumberLength && OrderNumberPattern().IsMatch(text)
            ? text
            : null;
    }

    private static string? NormalizeCurrency(string? value)
    {
        var text = value?.Trim().ToUpperInvariant();
        return text is { Length: StorefrontAttributedOrderConfiguration.MaxCurrencyLength } && text.All(char.IsAsciiLetterUpper) ? text : null;
    }

    [GeneratedRegex(@"^[\p{L}\p{Nd}\-_./#]+$", RegexOptions.CultureInvariant)]
    private static partial Regex OrderNumberPattern();
}
