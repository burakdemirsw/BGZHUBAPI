using System;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxComplaintTypes — firmanın müşteri şikâyetlerini topladığı başlıklar ("Ulaşılamıyor / dönüş yok", "Kargo gecikmesi"
/// gibi). Firma kendi listesini tutar; AI şikâyeti kaydederken aktif tiplerden birini seçer.
/// </summary>
public class InboxComplaintType : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Pasif tip yeni şikâyette seçilmez; eski kayıtlarda adıyla görünmeye devam eder.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// dbo.InboxComplaints — bir konuşmada müşterinin dile getirdiği şikâyet: tip + açıklama. Inbox'ın kendi kaydıdır, kaynaktan
/// aktarılmaz. ConversationId konuşmanın kimliğidir (= kaynak kaydın kimliği); AI kaydı konuşma Inbox'a aktarılmadan
/// yazabildiği için yabancı anahtar yoktur.
/// </summary>
public class InboxComplaint : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ConversationId { get; set; }
    /// <summary>Uyan tip yoksa (AI seçemediyse) null; ekranda "Tip verilmemiş" görünür.</summary>
    public Guid? TypeId { get; set; }
    public string Description { get; set; } = string.Empty;
    /// <summary>Kaydı sohbetteki AI asistan yazdı; kullanıcı düzeltirse de AI kaydı olarak kalır.</summary>
    public bool IsAiRecorded { get; set; }
    /// <summary>Panelden kaydeden kullanıcı; AI kaydında null.</summary>
    public Guid? CreatedByUserId { get; set; }
    /// <summary>Firma şikâyeti çözümledi; yeni kayıt çözümlenmemiş başlar.</summary>
    public bool IsResolved { get; set; }
    /// <summary>Çözümlendi işaretlendiği an (UTC); çözümlenmemişse null.</summary>
    public DateTime? ResolvedDate { get; set; }
    /// <summary>Çözümlendi işaretleyen kullanıcı; çözümlenmemişse null.</summary>
    public Guid? ResolvedByUserId { get; set; }

    public virtual InboxComplaintType? Type { get; set; }
}
