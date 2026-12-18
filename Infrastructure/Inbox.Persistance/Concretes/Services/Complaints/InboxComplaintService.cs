using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;
using Inbox.Domain.Exceptions;
using Inbox.Persistance.Concretes.Services.Conversations;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Complaints;

/// <inheritdoc />
public sealed class InboxComplaintService(
    InboxAccessService accessService,
    IInboxReferenceRepository referenceRepository,
    IInboxRepository<InboxComplaintType> typeRepository,
    IInboxRepository<InboxComplaint> complaintRepository,
    IInboxRepository<InboxConversation> conversationRepository) : IInboxComplaintService
{
    /// <summary>Listenin üst sınırı; ekran süzgeci ve sayfalamayı kendisi yapar.</summary>
    private const int MaxListCount = 5000;

    // ══════════════════════════════════════════════════════════════════════════════
    // Tipler
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<InboxComplaintTypeResponse>> GetTypesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        return await QueryTypesAsync(access.CompanyId, null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxComplaintTypeResponse> CreateTypeAsync(Guid userId, CreateInboxComplaintTypeRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var name = InboxComplaintText.ReadTypeName(request.Name);
        await EnsureNameFreeAsync(access.CompanyId, name, null, cancellationToken);

        var now = DateTime.UtcNow;
        var type = new InboxComplaintType { Id = Guid.NewGuid(), CompanyId = access.CompanyId, Name = name, IsActive = true, CreatedDate = now, UpdatedDate = now };
        await typeRepository.AddAsync(type);
        await typeRepository.SaveChangesAsync();
        return new InboxComplaintTypeResponse(type.Id, type.Name, type.IsActive, 0, type.CreatedDate);
    }

    /// <inheritdoc />
    public async Task<InboxComplaintTypeResponse> UpdateTypeAsync(Guid userId, Guid id, UpdateInboxComplaintTypeRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var type = await FindTypeAsync(access.CompanyId, id, cancellationToken);
        var name = InboxComplaintText.ReadTypeName(request.Name);
        if (!string.Equals(type.Name, name, StringComparison.Ordinal))
            await EnsureNameFreeAsync(access.CompanyId, name, type.Id, cancellationToken);

        type.Name = name;
        type.IsActive = request.IsActive;
        type.UpdatedDate = DateTime.UtcNow;
        await typeRepository.SaveChangesAsync();
        return (await QueryTypesAsync(access.CompanyId, type.Id, cancellationToken)).Single();
    }

    /// <inheritdoc />
    public async Task DeleteTypeAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var type = await FindTypeAsync(access.CompanyId, id, cancellationToken);
        if (await complaintRepository.GetWhere(c => c.TypeId == type.Id, tracking: false).AnyAsync(cancellationToken))
            throw InboxErrors.ComplaintTypeInUse;

        typeRepository.Remove(type);
        await typeRepository.SaveChangesAsync();
    }

    private async Task<List<InboxComplaintTypeResponse>> QueryTypesAsync(Guid companyId, Guid? id, CancellationToken cancellationToken)
    {
        var complaints = complaintRepository.GetAll(tracking: false);
        var rows = await typeRepository
            .GetWhere(t => t.CompanyId == companyId && (id == null || t.Id == id), tracking: false)
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.Name, t.IsActive, t.CreatedDate, Count = complaints.Count(c => c.TypeId == t.Id) })
            .ToListAsync(cancellationToken);
        return rows.Select(t => new InboxComplaintTypeResponse(t.Id, t.Name, t.IsActive, t.Count, t.CreatedDate)).ToList();
    }

    private async Task<InboxComplaintType> FindTypeAsync(Guid companyId, Guid id, CancellationToken cancellationToken)
        => await typeRepository.GetWhere(t => t.Id == id && t.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken)
            ?? throw InboxErrors.ComplaintTypeNotFound;

    /// <summary>Ad firmada tekildir; veritabanının harf duyarsız karşılaştırmasıyla bakılır.</summary>
    private async Task EnsureNameFreeAsync(Guid companyId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await typeRepository.GetWhere(t => t.CompanyId == companyId && t.Name == name && t.Id != exceptId, tracking: false).AnyAsync(cancellationToken))
            throw InboxErrors.ComplaintTypeNameTaken;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Şikâyetler
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<InboxComplaintResponse>> GetListAsync(Guid userId, InboxComplaintListRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var (from, to) = InboxQueries.DayRange(request.StartDate, request.EndDate);
        var conversationId = request.ConversationId;
        var isResolved = request.IsResolved;
        return await QueryAsync(access, q => q.Where(c =>
            (conversationId == null || c.ConversationId == conversationId)
            && (from == null || c.CreatedDate >= from)
            && (to == null || c.CreatedDate < to)
            && (isResolved == null || c.IsResolved == isResolved)), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxComplaintResponse> CreateAsync(Guid userId, CreateInboxComplaintRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var isVisible = await conversationRepository.GetAll(tracking: false).WhereVisible(access)
            .AnyAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (!isVisible)
            throw InboxErrors.ConversationNotFound;

        var typeId = await ResolveTypeIdAsync(access.CompanyId, request.TypeId, null, cancellationToken);
        var now = DateTime.UtcNow;
        var complaint = new InboxComplaint
        {
            Id = Guid.NewGuid(),
            CompanyId = access.CompanyId,
            ConversationId = request.ConversationId,
            TypeId = typeId,
            Description = InboxComplaintText.ReadDescription(request.Description),
            IsAiRecorded = false,
            CreatedByUserId = userId,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await complaintRepository.AddAsync(complaint);
        await complaintRepository.SaveChangesAsync();
        return await GetOneAsync(access, complaint.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxComplaintResponse> UpdateAsync(Guid userId, Guid id, UpdateInboxComplaintRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var complaint = await FindEditableAsync(access, id, cancellationToken);
        complaint.TypeId = await ResolveTypeIdAsync(access.CompanyId, request.TypeId, complaint.TypeId, cancellationToken);
        complaint.Description = InboxComplaintText.ReadDescription(request.Description);
        complaint.UpdatedDate = DateTime.UtcNow;
        await complaintRepository.SaveChangesAsync();
        return await GetOneAsync(access, complaint.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxComplaintResponse> SetResolvedAsync(Guid userId, Guid id, SetInboxComplaintResolvedRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var complaint = await FindEditableAsync(access, id, cancellationToken);
        if (complaint.IsResolved != request.IsResolved)
        {
            var now = DateTime.UtcNow;
            complaint.IsResolved = request.IsResolved;
            complaint.ResolvedDate = request.IsResolved ? now : null;
            complaint.ResolvedByUserId = request.IsResolved ? userId : null;
            complaint.UpdatedDate = now;
            await complaintRepository.SaveChangesAsync();
        }
        return await GetOneAsync(access, complaint.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);
        var complaint = await FindEditableAsync(access, id, cancellationToken);
        complaintRepository.Remove(complaint);
        await complaintRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Kullanıcının görebildiği konuşmanın şikâyeti. İç sorgu izlenen sorgudan kurulur: iç sorgudaki AsNoTracking bütün sorguyu
    /// izlenmez yapar, değişiklik kaydedilmez.
    /// </summary>
    private async Task<InboxComplaint> FindEditableAsync(InboxAccess access, Guid id, CancellationToken cancellationToken)
    {
        var visible = conversationRepository.GetAll().WhereVisible(access);
        return await complaintRepository
            .GetWhere(c => c.Id == id && c.CompanyId == access.CompanyId && visible.Any(v => v.Id == c.ConversationId))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw InboxErrors.ComplaintNotFound;
    }

    /// <summary>Seçilen tip firmanın aktif tipi olmalı; düzenlemede kaydın bugünkü (pasifleşmiş) tipi korunabilir.</summary>
    private async Task<Guid?> ResolveTypeIdAsync(Guid companyId, Guid? typeId, Guid? currentTypeId, CancellationToken cancellationToken)
    {
        if (typeId is not { } id || id == currentTypeId)
            return typeId;

        var exists = await typeRepository.GetWhere(t => t.Id == id && t.CompanyId == companyId && t.IsActive, tracking: false).AnyAsync(cancellationToken);
        return exists ? id : throw InboxErrors.ComplaintTypeNotFound;
    }

    private async Task<InboxComplaintResponse> GetOneAsync(InboxAccess access, Guid id, CancellationToken cancellationToken)
        => (await QueryAsync(access, q => q.Where(c => c.Id == id), cancellationToken)).FirstOrDefault()
            ?? throw InboxErrors.ComplaintNotFound;

    /// <summary>Şikâyetler konuşmalarıyla; görünmeyen kanaldaki (ya da henüz aktarılmamış) konuşmanın şikâyeti gelmez.</summary>
    private async Task<List<InboxComplaintResponse>> QueryAsync(
        InboxAccess access, Func<IQueryable<InboxComplaint>, IQueryable<InboxComplaint>> filter, CancellationToken cancellationToken)
    {
        var complaints = filter(complaintRepository.GetWhere(c => c.CompanyId == access.CompanyId, tracking: false));
        var conversations = conversationRepository.GetAll(tracking: false).WhereVisible(access);
        var rows = await complaints
            .Join(conversations, c => c.ConversationId, v => v.Id, (c, v) => new
            {
                c.Id,
                c.ConversationId,
                v.TypeCode,
                c.TypeId,
                TypeName = c.Type != null ? c.Type.Name : null,
                c.Description,
                c.IsAiRecorded,
                c.CreatedByUserId,
                c.CreatedDate,
                c.UpdatedDate,
                c.IsResolved,
                c.ResolvedDate,
                c.ResolvedByUserId,
                v.ContactName,
                ChannelName = v.Channel!.DisplayName,
                v.Channel.CompanyExtensionId,
            })
            .OrderByDescending(r => r.CreatedDate)
            .Take(MaxListCount)
            .ToListAsync(cancellationToken);

        var userNames = await referenceRepository.GetUserNamesAsync(
            rows.SelectMany(r => new[] { r.CreatedByUserId, r.ResolvedByUserId }).OfType<Guid>().Distinct().ToList(), cancellationToken);
        var platforms = await referenceRepository.GetPlatformsAsync(
            rows.Where(r => r.CompanyExtensionId != null).Select(r => r.CompanyExtensionId!.Value).Distinct().ToList(), cancellationToken);

        return rows.Select(r => new InboxComplaintResponse(
                r.Id,
                r.ConversationId,
                InboxCodes.ConversationTypes.NameOf(r.TypeCode),
                r.TypeId,
                r.TypeName,
                r.Description,
                r.IsAiRecorded,
                r.CreatedByUserId is { } createdBy ? userNames.GetValueOrDefault(createdBy) : null,
                r.CreatedDate,
                r.UpdatedDate,
                r.IsResolved,
                r.ResolvedDate,
                r.ResolvedByUserId is { } resolvedBy ? userNames.GetValueOrDefault(resolvedBy) : null,
                r.ContactName,
                r.ChannelName,
                r.CompanyExtensionId is { } extensionId ? platforms.GetValueOrDefault(extensionId) : null))
            .ToList();
    }

    /// <summary>Şikâyetler Sohbetler'in parçasıdır: en az bir kanalın konuşmalarını görebilen kullanıcı kullanır.</summary>
    private async Task<InboxAccess> GetAccessAsync(Guid userId, CancellationToken cancellationToken)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        return access.Adapters.Count > 0 ? access : throw InboxErrors.ComplaintAccessDenied;
    }
}
