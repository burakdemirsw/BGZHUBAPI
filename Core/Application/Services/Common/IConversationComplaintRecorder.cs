#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Konuşmayı yürüten AI'nın (site asistanı) müşteri şikâyetini kaydetmesi. Kayıtlar Sohbetler'in şikâyet listesine düşer
/// (Inbox katmanı uygular); kanal katmanları Inbox'a bağımlı olmadan bu arayüzü kullanır.
/// </summary>
public interface IConversationComplaintRecorder
{
    /// <summary>Firmanın aktif şikâyet tiplerinin adları; AI bunlardan birini seçer. Tip yoksa boş liste.</summary>
    Task<IReadOnlyList<string>> GetActiveTypeNamesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şikâyeti kaydeder. Konuşmada aynı tipte çözümlenmemiş AI kaydı varsa açıklamasını günceller; aynı tipi kullanıcı
    /// kaydettiyse dokunmaz. O tipteki kayıtlar çözümlendiyse yeni kayıt açılır. Bilinmeyen tip adı tipsiz kaydedilir.
    /// </summary>
    Task<ConversationComplaintRecordStatus> RecordAsync(ConversationComplaintRecord record, CancellationToken cancellationToken = default);
}

/// <param name="CompanyId">Konuşmanın şirketi (kaynak kayıttan).</param>
/// <param name="ConversationId">Konuşmanın kaynak kimliği (site sohbetinde oturum kimliği).</param>
/// <param name="TypeName">Aktif tiplerden birinin adı; uyan tip yoksa null.</param>
/// <param name="Description">Şikâyetin kısa açıklaması; sınırı aşarsa kısaltılır.</param>
public sealed record ConversationComplaintRecord(Guid CompanyId, Guid ConversationId, string? TypeName, string Description);

public enum ConversationComplaintRecordStatus
{
    Created,
    Updated,
    /// <summary>Aynı tipte şikâyet konuşmada zaten kayıtlı (kullanıcı kaydetti); değiştirilmedi.</summary>
    AlreadyRecorded,
}
