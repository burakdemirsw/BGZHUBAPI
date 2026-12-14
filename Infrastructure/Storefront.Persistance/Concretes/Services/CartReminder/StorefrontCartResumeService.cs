using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.CartReminder;

/// <inheritdoc />
public class StorefrontCartResumeService(
    IStorefrontRepository<StorefrontCartReminder> reminderRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontCartService cartService) : IStorefrontCartResumeService
{
    private const string WelcomeText = "Tekrar hoş geldiniz! Sepetiniz burada, kaldığınız yerden devam edebilirsiniz.";
    private const string MissingText = " Artık satışta olmayan ürünler sepete eklenmedi.";
    private const string EmptyText = "Bu sepette bekleyen ürün kalmadı. İsterseniz size yeni ürünler bulayım.";
    private const string StoppedText = "Size artık sepet hatırlatması ve kampanya SMS'i göndermeyeceğiz.";

    /// <inheritdoc />
    public async Task<StorefrontCartReminder> FindAsync(StorefrontWidget widget, string? code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw StorefrontErrors.CartReminderLinkInvalid;

        var hash = StorefrontTokens.Hash(code.Trim());
        var now = DateTime.UtcNow;
        return await reminderRepository
            .GetWhere(r => r.CodeHash == hash && r.CompanyId == widget.CompanyId && r.ExpireDate > now)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.CartReminderLinkInvalid;
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> ResumeAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCartReminder reminder, CancellationToken cancellationToken = default)
    {
        var isComplete = session.Id == reminder.SessionId || await CopyLinesAsync(widget, session, reminder.CartId, cancellationToken);

        var now = DateTime.UtcNow;
        reminder.OpenedDate ??= now;
        reminder.ResumedSessionId = session.Id;
        reminder.UpdatedDate = now;
        await reminderRepository.SaveChangesAsync();

        var cart = await cartService.GetCartAsync(session, cancellationToken);
        var canStop = await sessionRepository.GetWhere(s => s.Id == reminder.SessionId && s.AdvertSmsPhone != null, tracking: false).AnyAsync(cancellationToken);
        var text = cart.Lines.Count == 0 ? EmptyText : isComplete ? WelcomeText : WelcomeText + MissingText;
        return new StorefrontActionResult(text, cart with { CanStopReminders = canStop });
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> StopAsync(StorefrontChatSession session, CancellationToken cancellationToken = default)
    {
        var phone = await reminderRepository
            .GetWhere(r => r.SessionId == session.Id || r.ResumedSessionId == session.Id, tracking: false)
            .OrderByDescending(r => r.UpdatedDate)
            .Select(r => r.Phone)
            .FirstOrDefaultAsync(cancellationToken) ?? session.AdvertSmsPhone;

        if (phone is not null)
        {
            await sessionRepository
                .GetWhere(s => s.CompanyId == session.CompanyId && s.AdvertSmsPhone == phone, tracking: false)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AdvertSmsPhone, (string?)null)
                    .SetProperty(x => x.AdvertSmsConsentDate, (DateTime?)null), cancellationToken);

            var communications = communicationRepository.GetWhere(
                c => c.CompanyId == session.CompanyId
                    && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile
                    && c.NormalizedAddress == phone,
                tracking: false);
            await customerRepository
                .GetWhere(c => communications.Any(x => x.CustomerId == c.Id), tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsSendAdvertSms, false), cancellationToken);
            await communications.ExecuteUpdateAsync(s => s.SetProperty(x => x.CanSendAdvert, false), cancellationToken);
        }

        StorefrontAdvertSmsConsent.Withdraw(session);
        return new StorefrontActionResult(StoppedText, await cartService.GetCartAsync(session, cancellationToken));
    }

    /// <summary>Sepetin ürünlerini bu sohbetin sepetine ekler (canlı fiyat ve stokla). Eklenemeyen ürün varsa false.</summary>
    private async Task<bool> CopyLinesAsync(StorefrontWidget widget, StorefrontChatSession session, Guid cartId, CancellationToken cancellationToken)
    {
        var lines = await cartRepository
            .GetWhere(c => c.Id == cartId && c.StatusCode == StorefrontCodes.CartStatuses.Open, tracking: false)
            .SelectMany(c => c.Lines)
            .OrderBy(l => l.CreatedDate)
            .Select(l => new { l.ExternalProductId, l.ExternalVariantId, l.Quantity })
            .ToListAsync(cancellationToken);
        // Bağlantıya ikinci kez basılırsa ürünler çoğalmaz.
        var existing = await cartRepository
            .GetWhere(c => c.SessionId == session.Id && c.StatusCode == StorefrontCodes.CartStatuses.Open, tracking: false)
            .SelectMany(c => c.Lines)
            .Select(l => l.ExternalVariantId)
            .ToListAsync(cancellationToken);

        var isComplete = true;
        foreach (var line in lines.Where(l => !existing.Contains(l.ExternalVariantId)))
        {
            try
            {
                await cartService.AddAsync(widget, session, line.ExternalProductId, line.ExternalVariantId, line.Quantity, cancellationToken);
            }
            catch (AppException)
            {
                // Ürün satıştan kalktı ya da istenen adet kalmadı: diğer ürünler eklenir, ziyaretçiye söylenir.
                isComplete = false;
            }
        }

        return isComplete;
    }
}
