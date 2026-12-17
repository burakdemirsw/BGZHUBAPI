using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed class StorefrontBlockedPhoneService(
    IStorefrontRepository<StorefrontBlockedPhone> blockedPhoneRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontChatNotifier notifier) : IStorefrontBlockedPhoneService
{
    private const int MaxNoteLength = 200;

    /// <inheritdoc />
    public async Task<List<StorefrontBlockedPhoneResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var blocks = await blockedPhoneRepository
            .GetWhere(b => b.CompanyId == companyId, tracking: false)
            .OrderByDescending(b => b.CreatedDate)
            .ToListAsync(cancellationToken);
        return await ToResponsesAsync(companyId, blocks, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontBlockedPhoneResponse> AddAsync(Guid userId, AddStorefrontBlockedPhoneRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var phone = StorefrontContactRules.NormalizeMobile(request.Phone);
        var note = StorefrontContactRules.Optional(request.Note, "Not", MaxNoteLength);
        if (await FindAsync(companyId, phone, cancellationToken) is not null)
            throw StorefrontErrors.BlockedPhoneExists(StorefrontContactRules.FormatMobile(phone));

        await ApplyAsync(companyId, [phone], isBlocked: true, userId, note, cancellationToken);

        var block = await FindAsync(companyId, phone, cancellationToken) ?? throw StorefrontErrors.BlockedPhoneNotFound;
        return (await ToResponsesAsync(companyId, [block], cancellationToken))[0];
    }

    /// <inheritdoc />
    public async Task RemoveAsync(Guid userId, RemoveStorefrontBlockedPhoneRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var phone = await blockedPhoneRepository
            .GetWhere(b => b.Id == request.Id && b.CompanyId == companyId, tracking: false)
            .Select(b => b.Phone)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.BlockedPhoneNotFound;

        await ApplyAsync(companyId, [phone], isBlocked: false, userId, note: null, cancellationToken);
    }

    /// <inheritdoc />
    public Task SetSessionBlockedAsync(StorefrontChatSession session, bool isBlocked, Guid userId, CancellationToken cancellationToken = default)
        => ApplyToSessionAsync(session, isBlocked, userId, note: null, cancellationToken);

    /// <inheritdoc />
    public Task BlockSessionAsync(StorefrontChatSession session, string note, CancellationToken cancellationToken = default)
        => ApplyToSessionAsync(session, isBlocked: true, userId: null, note.Length > MaxNoteLength ? note[..MaxNoteLength] : note, cancellationToken);

    private async Task ApplyToSessionAsync(StorefrontChatSession session, bool isBlocked, Guid? userId, string? note, CancellationToken cancellationToken)
    {
        var phones = await GetSessionPhonesAsync(session, cancellationToken);
        if (phones.Count > 0)
            await ApplyAsync(session.CompanyId, phones, isBlocked, userId, note, cancellationToken);

        // Telefonu bilinmeyen kişinin yalnız bu sohbeti engellenir
        if (session.IsBlocked == isBlocked)
            return;
        Mark(session, isBlocked, userId, DateTime.UtcNow);
        await sessionRepository.SaveChangesAsync();
        await NotifyStateAsync(session);
    }

    /// <inheritdoc />
    public async Task<StorefrontBlockedPhone?> FindAsync(Guid companyId, string? phone, CancellationToken cancellationToken = default)
        => StorefrontContactRules.TryNormalizeMobile(phone) is { } normalized
            ? await blockedPhoneRepository
                .GetWhere(b => b.CompanyId == companyId && b.Phone == normalized, tracking: false)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

    /// <summary>Numaraları listeye yazar / listeden çıkarır ve sohbetlerini buna göre işaretler; hepsi birlikte kaydedilir.</summary>
    private async Task ApplyAsync(Guid companyId, IReadOnlyCollection<string> phones, bool isBlocked, Guid? userId, string? note, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var listed = await blockedPhoneRepository
            .GetWhere(b => b.CompanyId == companyId && phones.Contains(b.Phone))
            .ToListAsync(cancellationToken);
        if (isBlocked)
        {
            foreach (var phone in phones.Except(listed.Select(b => b.Phone)))
            {
                await blockedPhoneRepository.AddAsync(new StorefrontBlockedPhone
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    Phone = phone,
                    Note = note,
                    CreatedByUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now,
                });
            }
        }
        else
        {
            blockedPhoneRepository.RemoveRange(listed);
        }

        var sessions = await (await SessionsOfAsync(companyId, phones, tracking: true, cancellationToken))
            .Where(s => s.IsBlocked != isBlocked)
            .ToListAsync(cancellationToken);
        if (!isBlocked)
            sessions = await ExceptOtherBlocksAsync(companyId, phones, sessions, cancellationToken);
        foreach (var session in sessions)
            Mark(session, isBlocked, userId, now);

        await sessionRepository.SaveChangesAsync();
        foreach (var session in sessions)
            await NotifyStateAsync(session);
    }

    /// <summary>Sohbetin başında yazılan telefonla siparişteki farklı olabilir: diğeri hâlâ listedeyse sohbetin engeli sürer.</summary>
    private async Task<List<StorefrontChatSession>> ExceptOtherBlocksAsync(
        Guid companyId, IReadOnlyCollection<string> removed, List<StorefrontChatSession> sessions, CancellationToken cancellationToken)
    {
        if (sessions.Count == 0)
            return sessions;

        var others = await blockedPhoneRepository
            .GetWhere(b => b.CompanyId == companyId && !removed.Contains(b.Phone), tracking: false)
            .Select(b => b.Phone)
            .ToListAsync(cancellationToken);
        if (others.Count == 0)
            return sessions;

        var ids = sessions.Select(s => s.Id).ToList();
        var stillBlocked = await (await SessionsOfAsync(companyId, others, tracking: false, cancellationToken))
            .Where(s => ids.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
        return sessions.Where(s => !stillBlocked.Contains(s.Id)).ToList();
    }

    /// <summary>Numaraların sohbetleri: başında bu telefon yazılan ya da müşterisi bu telefonla kayıtlı olan.</summary>
    private async Task<IQueryable<StorefrontChatSession>> SessionsOfAsync(
        Guid companyId, IReadOnlyCollection<string> phones, bool tracking, CancellationToken cancellationToken)
    {
        var customerIds = await Mobiles(companyId)
            .Where(c => phones.Contains(c.NormalizedAddress))
            .Select(c => c.CustomerId)
            .ToListAsync(cancellationToken);
        return sessionRepository.GetWhere(s => s.CompanyId == companyId
            && ((s.VisitorPhone != null && phones.Contains(s.VisitorPhone))
                || (s.CustomerId != null && customerIds.Contains(s.CustomerId.Value))), tracking);
    }

    private async Task<List<string>> GetSessionPhonesAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var phones = session.CustomerId is { } customerId
            ? await Mobiles(session.CompanyId).Where(c => c.CustomerId == customerId).Select(c => c.NormalizedAddress).ToListAsync(cancellationToken)
            : [];
        if (!string.IsNullOrEmpty(session.VisitorPhone))
            phones.Add(session.VisitorPhone);
        return phones.Distinct().ToList();
    }

    private IQueryable<StorefrontCustomerCommunication> Mobiles(Guid companyId)
        => communicationRepository.GetWhere(
            c => c.CompanyId == companyId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile, tracking: false);

    private async Task<List<StorefrontBlockedPhoneResponse>> ToResponsesAsync(
        Guid companyId, List<StorefrontBlockedPhone> blocks, CancellationToken cancellationToken)
    {
        if (blocks.Count == 0)
            return [];

        var phones = blocks.Select(b => b.Phone).ToList();
        var customerPhones = (await Mobiles(companyId)
                .Where(c => phones.Contains(c.NormalizedAddress))
                .Select(c => new { c.CustomerId, Phone = c.NormalizedAddress })
                .ToListAsync(cancellationToken))
            .ToLookup(c => c.Phone, c => c.CustomerId);
        var sessions = await (await SessionsOfAsync(companyId, phones, tracking: false, cancellationToken))
            .Where(StorefrontChatSession.IsListed)
            .OrderByDescending(s => s.LastMessageDate ?? s.CreatedDate)
            .Select(s => new { s.Id, s.VisitorPhone, s.VisitorName, s.CustomerId })
            .ToListAsync(cancellationToken);
        var userNames = await referenceRepository.GetUserNamesAsync(
            blocks.Where(b => b.CreatedByUserId != null).Select(b => b.CreatedByUserId!.Value).Distinct().ToList(), cancellationToken);

        return blocks.Select(b =>
            {
                var own = sessions
                    .Where(s => s.VisitorPhone == b.Phone || (s.CustomerId is { } id && customerPhones[b.Phone].Contains(id)))
                    .ToList();
                return new StorefrontBlockedPhoneResponse(
                    b.Id,
                    StorefrontContactRules.FormatMobile(b.Phone),
                    b.Note,
                    own.Select(s => s.VisitorName).FirstOrDefault(name => !string.IsNullOrEmpty(name)),
                    own.FirstOrDefault()?.Id,
                    b.CreatedByUserId is { } userId ? userNames.GetValueOrDefault(userId) : null,
                    b.CreatedDate);
            })
            .ToList();
    }

    private static void Mark(StorefrontChatSession session, bool isBlocked, Guid? userId, DateTime now)
    {
        session.IsBlocked = isBlocked;
        session.BlockedByUserId = isBlocked ? userId : null;
        session.BlockedDate = isBlocked ? now : null;
        session.UpdatedDate = now;
    }

    private Task NotifyStateAsync(StorefrontChatSession session)
        => notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
}
