using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Inbox.Application.Repositories;
using Inbox.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Complaints;

/// <summary>
/// AI'nın (site asistanı) konuşmada duyduğu şikâyeti Sohbetler'in şikâyet listesine yazar. Kullanıcı yetkisine bakılmaz:
/// çağıran, konuşmanın şirketini kendi kaydından verir.
/// </summary>
public sealed class InboxComplaintRecorder(
    IInboxRepository<InboxComplaintType> typeRepository,
    IInboxRepository<InboxComplaint> complaintRepository) : IConversationComplaintRecorder
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveTypeNamesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => await typeRepository.GetWhere(t => t.CompanyId == companyId && t.IsActive, tracking: false)
            .OrderBy(t => t.Name)
            .Select(t => t.Name)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<ConversationComplaintRecordStatus> RecordAsync(ConversationComplaintRecord record, CancellationToken cancellationToken = default)
    {
        var description = InboxComplaintText.FitDescription(record.Description)
            ?? throw new ArgumentException("Şikâyetin açıklaması boş.", nameof(record));
        var typeId = await FindTypeIdAsync(record.CompanyId, record.TypeName, cancellationToken);

        // Aynı konuşmada aynı tipte tek açık kayıt: AI yeni bilgi verdikçe kendi kaydını günceller, kullanıcının kaydına dokunmaz.
        // Çözümlenmiş kayda dokunulmaz; müşteri sonradan yine şikâyet ederse yeni (çözümlenmemiş) kayıt açılır.
        var existing = await complaintRepository
            .GetWhere(c => c.CompanyId == record.CompanyId && c.ConversationId == record.ConversationId && c.TypeId == typeId && !c.IsResolved)
            .OrderBy(c => c.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        var now = DateTime.UtcNow;
        if (existing is not null)
        {
            if (!existing.IsAiRecorded)
                return ConversationComplaintRecordStatus.AlreadyRecorded;

            existing.Description = description;
            existing.UpdatedDate = now;
            await complaintRepository.SaveChangesAsync();
            return ConversationComplaintRecordStatus.Updated;
        }

        await complaintRepository.AddAsync(new InboxComplaint
        {
            Id = Guid.NewGuid(),
            CompanyId = record.CompanyId,
            ConversationId = record.ConversationId,
            TypeId = typeId,
            Description = description,
            IsAiRecorded = true,
            CreatedDate = now,
            UpdatedDate = now,
        });
        await complaintRepository.SaveChangesAsync();
        return ConversationComplaintRecordStatus.Created;
    }

    /// <summary>Firmanın aktif tiplerinden adı eşleşen (harf duyarsız); bulunamazsa tipsiz kaydedilir.</summary>
    private async Task<Guid?> FindTypeIdAsync(Guid companyId, string? typeName, CancellationToken cancellationToken)
    {
        var name = InboxComplaintText.SingleLine(typeName);
        if (name.Length == 0)
            return null;

        return await typeRepository.GetWhere(t => t.CompanyId == companyId && t.IsActive && t.Name == name, tracking: false)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
