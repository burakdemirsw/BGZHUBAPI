using Ai.Application.Services;

namespace Api.Common;

/// <summary>
/// Ucu AI Sohbet'e açar: kullanıcı işi sohbette yazarak yapar (<see cref="IAiAppActionGateway"/>). Uç soran kullanıcı adına
/// çalışır, sınıfın ve ucun yetki filtreleri (<see cref="AppAccessRequiredAttribute"/>, <see cref="MenuAccessRequiredAttribute"/>
/// …) aynen uygulanır. Okuma onaysızdır; <see cref="AiAppActionKind.Change"/> kullanıcı sohbette onaylamadan çalışmaz.
/// <para>
/// İşaretlenmez: silme, ödeme, şifre / anahtar / bağlantı bilgisi, kullanıcı / rol / yetki ve müşteriye ya da pazaryerine giden
/// işler (ayrı onay kuralı gelene kadar); şirket denetimi yapmayan uç (başka şirketin kimliğiyle kayıt okunabiliyorsa) da açılmaz.
/// Alanlar gövdeden, rotadan (<c>{id}</c>) ve sorgudan gelir; şirket alanı (<c>companyId</c>) modele gösterilmez, sohbetin
/// şirketi yazılır. Sınıfa <see cref="AiActionAppAttribute"/> konur.
/// </para>
/// </summary>
/// <param name="name">Değişmeyen ad, uygulama önekli, ör. <c>smart_alerts.save_automation</c>; sohbet kayıtlarında geçer.</param>
/// <param name="kind">Okuma mı, değişiklik mi.</param>
/// <param name="description">Müşterinin diliyle ne yaptığı; modele gider.</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AiActionAttribute(string name, AiAppActionKind kind, string description) : Attribute
{
    public string Name { get; } = name;

    public AiAppActionKind Kind { get; } = kind;

    public string Description { get; } = description;

    /// <summary>
    /// İşi kullanabilmek için rolünde açık olması gereken ekranın menü adresi (<see cref="MenuUrls"/>); boşsa ucun kendi
    /// <see cref="MenuAccessRequiredAttribute"/>'ı. Ekranı göremeyen kullanıcıya iş listelenmez.
    /// </summary>
    public string? MenuUrl { get; set; }

    /// <summary>Değişecek kaydın bugünkü hâlini okuyan işin adı; model değiştirmeden önce görür.</summary>
    public string? CurrentValueAction { get; set; }

    /// <summary>
    /// Modele yalnız işin ayrıntısında (alanlarıyla birlikte) gösterilen uyarı: alanların anlamı, dikkat edilecek yan etki. Liste
    /// kısa kalsın diye <see cref="Description"/>'a yazılmaz.
    /// </summary>
    public string? Guidance { get; set; }

    /// <summary>
    /// Yanıtta modele gösterilmeyen alanlar (JSON adı, her derinlikte): IBAN, takip bağlantısının adresi, site anahtarı gibi
    /// şifre yerine geçen ya da sohbete girmemesi gereken değerler.
    /// </summary>
    public string[]? HiddenFields { get; set; }
}

/// <summary>Sınıftaki <see cref="AiActionAttribute"/> işlerinin ait olduğu uygulamanın ekrandaki adı.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AiActionAppAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
