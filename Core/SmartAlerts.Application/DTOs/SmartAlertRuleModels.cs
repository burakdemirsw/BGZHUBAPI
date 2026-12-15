using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uyarının çalışmak için seçili kanallarda aradığı veri.</summary>
public enum SmartAlertRequirement
{
    /// <summary>Herhangi bir satış kanalı.</summary>
    Orders,

    /// <summary>Stok ve fiyatı okunan e-ticaret sitesi.</summary>
    Products,

    /// <summary>Kargoya son verme süresini bildiren pazaryeri.</summary>
    ShipDeadline,

    /// <summary>Sipariş Takip &amp; İade'deki iade talepleri.</summary>
    Returns
}

/// <summary>Uyarı durumunun tanımı; ekran, bildirim tipi ve varsayılanlar buradan gelir.</summary>
/// <param name="Code">Sabit kod (SmartAlertCodes.Rules).</param>
/// <param name="Icon">Ekrandaki simge (Font Awesome sınıfı).</param>
/// <param name="RepeatSilence">
/// Aynı konu bu süre içinde düzelip yeniden bozulursa uyarı açılır ama telefona bildirim gitmez (ör. iptalle bir adet stok
/// gelip hemen yeniden biten ürün).
/// </param>
/// <param name="ProductSelection">Ürün bazlı uyarıda ürünlerin elle seçilmesi; ürüne bakmayan uyarıda null.</param>
/// <param name="CustomerList">Uyarı şirketin kara listesine bakıyorsa listenin ekrandaki adı; bakmıyorsa null.</param>
public sealed record SmartAlertRuleDefinition(
    string Code,
    string Name,
    string Description,
    string Icon,
    SmartAlertRequirement Requirement,
    TimeSpan RepeatSilence,
    IReadOnlyList<SmartAlertParameterDefinition> Parameters,
    SmartAlertProductSelectionDefinition? ProductSelection = null,
    SmartAlertCustomerListDefinition? CustomerList = null);

/// <summary>Uyarının baktığı müşteri listesinin (kara liste) ekrandaki adı ve açıklaması.</summary>
public sealed record SmartAlertCustomerListDefinition(string Label, string Description);

/// <summary>Ürün bazlı uyarıda hangi ürünlere bakılacağının iki seçeneği; adları ve açıklamaları ekranda görünür.</summary>
/// <param name="Default">Uyarının kendi ölçüsü (ör. "Çok satanlar ve eklediklerim", "Bütün ürünler").</param>
/// <param name="OnlySelected">Yalnız elle seçilen ürünler.</param>
/// <param name="AddsToDefault">
/// Elle seçilen ürün varsayılan seçenekte de izlenir (ölçüye uymayan ürünü eklemek için). False ise liste yalnız ikinci
/// seçenekte kullanılır: varsayılan zaten bütün ürünlere bakar.
/// </param>
public sealed record SmartAlertProductSelectionDefinition(SmartAlertProductOption Default, SmartAlertProductOption OnlySelected, bool AddsToDefault);

/// <summary>Ürün seçiminin ekrandaki bir seçeneği.</summary>
public sealed record SmartAlertProductOption(string Label, string Description);

/// <summary>Uyarının bakacağı ürünler: şirketin elle seçtikleri ve yalnız onlara mı bakılacağı.</summary>
public sealed record SmartAlertProductScope(bool OnlySelected, IReadOnlySet<Guid> SelectedIds)
{
    /// <summary>Ürün izleniyor mu; sitedeki ürünle eşleşmeyen konu (null) yalnız bütün ürünlere bakılırken izlenir.</summary>
    public bool Covers(Guid? productId) => !OnlySelected || (productId is { } id && SelectedIds.Contains(id));
}

/// <summary>Uyarının şirkette değiştirilebilen sınırı.</summary>
public sealed record SmartAlertParameterDefinition(
    string Key,
    string Label,
    string Unit,
    string? Description,
    int DefaultValue,
    int MinValue,
    int MaxValue);

/// <summary>İzlenen kanalın kurallara verilen durumu.</summary>
/// <param name="AreOrdersFresh">Siparişleri yakın zamanda başarıyla okundu; değilse kanal için karar verilmez.</param>
/// <param name="IsCatchingUp">Geçmiş siparişleri hâlâ okunuyor; satış adetleri eksiktir.</param>
/// <param name="AreProductsFresh">Stok ve fiyatı yakın zamanda başarıyla okundu.</param>
public sealed record SmartAlertSourceState(
    Guid CompanyExtensionId,
    string Name,
    bool HasProducts,
    bool HasShipDeadline,
    DateTime? OrdersCoveredFrom,
    bool AreOrdersFresh,
    bool IsCatchingUp,
    bool AreProductsFresh,
    int OrderFailureCount,
    DateTime? LastOrderSuccessDate);

/// <summary>Kuralın değerlendirildiği şirket, kanallar, şirketin sınırları ve ürün seçimi.</summary>
public sealed record SmartAlertRuleContext(
    Guid CompanyId,
    IReadOnlyList<SmartAlertSourceState> Sources,
    IReadOnlyDictionary<string, int> Values,
    SmartAlertProductScope Products,
    DateTime Now)
{
    public int Value(string key) => Values[key];
}

/// <summary>Kuralın şu an geçerli bulduğu bir durum.</summary>
/// <param name="SubjectKey">Uyarının konusu; aynı konu için tek uyarı açık durur.</param>
/// <param name="Title">Konunun adı (ürün adı ya da kanal).</param>
/// <param name="Detail">Ne olduğu, güncel sayılarla.</param>
/// <param name="CompanyExtensionId">Uyarının kanalı; kanala bağlı değilse null.</param>
/// <param name="Renotify">Süren uyarı için yeniden bildirim koşulu; null ise yalnız açılırken bildirilir.</param>
public sealed record SmartAlertFinding(
    string SubjectKey,
    string Title,
    string Detail,
    Guid? CompanyExtensionId = null,
    string? LinkUrl = null,
    SmartAlertRenotify? Renotify = null);

/// <summary>Süren uyarıya sonradan katılan yeni kayıtlar için yeniden bildirim.</summary>
/// <param name="LatestChangeDate">Uyarıya son katılan kaydın anı (UTC); son bildirimden sonraysa yeniden bildirilir.</param>
/// <param name="MinInterval">İki bildirim arasındaki en kısa süre.</param>
public sealed record SmartAlertRenotify(DateTime LatestChangeDate, TimeSpan MinInterval);

/// <summary>Kuralın sonucu.</summary>
/// <param name="Findings">Geçerli durumlar.</param>
/// <param name="CanResolve">
/// Bulgular arasında olmayan açık uyarı (konu, kanal) için "düzeldi" denebilir mi. Okunamayan kanalın uyarısı düzelmiş
/// sayılmaz, olduğu gibi kalır.
/// </param>
public sealed record SmartAlertRuleResult(IReadOnlyList<SmartAlertFinding> Findings, Func<string, Guid?, bool> CanResolve)
{
    /// <summary>Karar verilemedi: açık uyarılara dokunulmaz.</summary>
    public static SmartAlertRuleResult Undecided { get; } = new([], (_, _) => false);
}

/// <summary>Telefon bildiriminin başlığı ve metni.</summary>
public sealed record SmartAlertNotificationText(string Title, string Body);
