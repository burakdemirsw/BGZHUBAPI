using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities.Common;
using Inbox.Application.DTOs;

namespace Inbox.Application.Repositories;

/// <summary>Mesaj Merkezi tabloları için generic repository (InboxDbContext); açık generic olarak kaydedilir.</summary>
public interface IInboxRepository<T> : IRepository<T> where T : BaseEntity
{
}

/// <summary>Ana sistem tablolarından (Users, CompanyExtensions, ExtensionDefinitions) salt okunur bilgiler.</summary>
public interface IInboxReferenceRepository
{
    /// <summary>Kullanıcının şirketi; kullanıcı yoksa ya da şirketsizse null.</summary>
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcıların görünen adı; bulunamayan kullanıcı sözlükte yer almaz.</summary>
    Task<Dictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>Şirketin engelli olmayan kullanıcıları (ada göre).</summary>
    Task<List<InboxAssigneeResponse>> GetAssigneesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Eklenti kayıtlarının platformu (ad, logo); bulunamayan kayıt sözlükte yer almaz.</summary>
    Task<Dictionary<Guid, InboxPlatformResponse>> GetPlatformsAsync(IReadOnlyCollection<Guid> companyExtensionIds, CancellationToken cancellationToken = default);
}
