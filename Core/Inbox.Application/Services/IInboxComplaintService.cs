using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;

namespace Inbox.Application.Services;

/// <summary>
/// Sohbetler'deki müşteri şikâyetleri: firmanın tip listesi ve konuşmalara bağlı şikâyet kayıtları (tip + açıklama). Şirket
/// oturumdaki kullanıcıdan çözülür; kullanıcı yalnız görebildiği konuşmaların şikâyetini görür ve değiştirir (InboxAccessService).
/// AI asistanın yazdığı kayıtlar <c>IConversationComplaintRecorder</c> (Application) üzerinden gelir.
/// </summary>
public interface IInboxComplaintService
{
    /// <summary>Firmanın bütün tipleri (pasifler dahil), ada göre.</summary>
    Task<List<InboxComplaintTypeResponse>> GetTypesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Tip ekler; ad firmada tekildir.</summary>
    Task<InboxComplaintTypeResponse> CreateTypeAsync(Guid userId, CreateInboxComplaintTypeRequest request, CancellationToken cancellationToken = default);

    Task<InboxComplaintTypeResponse> UpdateTypeAsync(Guid userId, Guid id, UpdateInboxComplaintTypeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Kullanılmayan tipi siler; şikâyeti olan tip silinmez (INBOX_011), pasif yapılır.</summary>
    Task DeleteTypeAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının görebildiği konuşmaların şikâyetleri, en yeni önce.</summary>
    Task<List<InboxComplaintResponse>> GetListAsync(Guid userId, InboxComplaintListRequest request, CancellationToken cancellationToken = default);

    Task<InboxComplaintResponse> CreateAsync(Guid userId, CreateInboxComplaintRequest request, CancellationToken cancellationToken = default);

    Task<InboxComplaintResponse> UpdateAsync(Guid userId, Guid id, UpdateInboxComplaintRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şikâyeti çözümlendi / çözümlenmedi yapar; çözümlenince işaretleyen kullanıcı ve an yazılır, geri alınınca silinir. Durum
    /// zaten istenen gibiyse kayıt değişmez.
    /// </summary>
    Task<InboxComplaintResponse> SetResolvedAsync(Guid userId, Guid id, SetInboxComplaintResolvedRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
