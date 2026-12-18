using System;

namespace Inbox.Application.DTOs;

/// <summary>Müşteri şikâyetinin ve tipinin uzunluk sınırları (client'taki COMPLAINT_LIMITS ile aynı).</summary>
public static class InboxComplaintLimits
{
    public const int TypeNameMax = 100;
    public const int DescriptionMax = 1000;
}

/// <summary>Şikâyet tipi; ComplaintCount: bu tipteki şikâyet sayısı (kullanılan tip silinemez, pasif yapılır).</summary>
public sealed record InboxComplaintTypeResponse(Guid Id, string Name, bool IsActive, int ComplaintCount, DateTime CreatedDate);

public sealed record CreateInboxComplaintTypeRequest(string Name);

public sealed record UpdateInboxComplaintTypeRequest(string Name, bool IsActive);

/// <summary>
/// Şikâyet listesi süzgeci: ConversationId verilirse yalnız o konuşmanın şikâyetleri, verilmezse tarih aralığındaki bütün
/// şikâyetler (tarihler gün olarak, ikisi de dahil). IsResolved verilirse yalnız çözümlenenler (true) ya da çözümlenmeyenler
/// (false).
/// </summary>
public sealed record InboxComplaintListRequest(Guid? ConversationId = null, DateTime? StartDate = null, DateTime? EndDate = null, bool? IsResolved = null);

/// <summary>
/// Şikâyet ve konuşmasının bilgisi. ConversationType: question / chat / direct. TypeId / TypeName tip verilmemişse null.
/// CreatedByName: kaydeden kullanıcı (AI kaydında null). ResolvedDate / ResolvedByName yalnız çözümlenmiş kayıtta dolu.
/// Konuşma bilgisi (kişi, hesap) konuşma henüz aktarılmadıysa boştur.
/// </summary>
public sealed record InboxComplaintResponse(
    Guid Id,
    Guid ConversationId,
    string? ConversationType,
    Guid? TypeId,
    string? TypeName,
    string Description,
    bool IsAiRecorded,
    string? CreatedByName,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    bool IsResolved,
    DateTime? ResolvedDate,
    string? ResolvedByName,
    string? ContactName,
    string? ChannelName,
    InboxPlatformResponse? Platform);

/// <summary>Panelden şikâyet kaydı; TypeId boşsa tip verilmemiş kaydedilir.</summary>
public sealed record CreateInboxComplaintRequest(Guid ConversationId, Guid? TypeId, string Description);

public sealed record UpdateInboxComplaintRequest(Guid? TypeId, string Description);

/// <summary>Şikâyeti çözümlendi (true) ya da çözümlenmedi (false) olarak işaretler.</summary>
public sealed record SetInboxComplaintResolvedRequest(bool IsResolved);
