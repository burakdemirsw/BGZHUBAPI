using System;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxSyncStates — kaynağın Mesaj Merkezi'ne nereye kadar aktarıldığı. Geçmiş kayıtların ilk aktarımı ve anlık
/// aktarımda kaçanların yakalanması aynı satırdan yürür.
/// </summary>
public class InboxSyncState : BaseEntity
{
    public string SourceCode { get; set; } = string.Empty;
    /// <summary>Kaynakta bu tarihe kadar güncellenen kayıtlar işlendi.</summary>
    public DateTime? LastSourceDate { get; set; }
    /// <summary>Son turda sırada bekleyen kayıt kaldı (ilk aktarım sürüyor).</summary>
    public bool HasMore { get; set; }
}
