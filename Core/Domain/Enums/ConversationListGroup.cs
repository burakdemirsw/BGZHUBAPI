namespace Domain.Enums;

/// <summary>
/// AI Sohbet listesinin, kullanıcının sabitlediği ve bölümlere ayırdığı sohbetlere göre süzülmesi.
/// </summary>
public enum ConversationListGroup
{
    /// <summary>Hepsi (varsayılan).</summary>
    All,

    /// <summary>Kullanıcının sabitledikleri.</summary>
    Pinned,

    /// <summary>Sabitlenmemiş ve bölüme konmamış olanlar.</summary>
    Ungrouped
}
