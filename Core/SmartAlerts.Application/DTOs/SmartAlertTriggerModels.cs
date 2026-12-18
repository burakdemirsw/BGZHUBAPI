using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartAlerts.Application.DTOs;

/// <summary>Otomasyonun konusu (ürün, sipariş, müşteri); otomasyon kurulurken ilk bu seçilir.</summary>
public sealed record SmartAlertSubjectDefinition(string Code, string Name, string Description, string Icon);

/// <summary>Otomasyonun olayı; ekran, bildirim tipi ve varsayılanlar buradan gelir.</summary>
/// <param name="Code">Sabit kod (SmartAlertCodes.Triggers).</param>
/// <param name="SubjectCode">Olayın konusu (SmartAlertCodes.Subjects).</param>
/// <param name="Icon">Ekrandaki simge (Font Awesome sınıfı).</param>
/// <param name="CountText">Çok konulu bildirimde sayının arkasına yazılan metin ("3 ürünün stoğu azaldı").</param>
/// <param name="Lifetime">
/// Uyarının son değişiklikten sonra açık kalacağı en uzun süre. Haber olaylarında (ör. sipariş iptal edildi) uyarı bununla sona
/// erer; null ise yalnız durum düzelince (ör. stok yeniden artınca) sona erer.
/// </param>
/// <param name="RepeatSilence">
/// Aynı konu bu süre içinde yeniden oluşursa uyarı açılır ama telefona bildirim gitmez (ör. iptalle bir adet stok gelip hemen
/// yeniden biten ürün).
/// </param>
/// <param name="ProductSelection">Ürüne bakan olayda ürünlerin elle seçilmesi; ürüne bakmayan olayda null.</param>
/// <param name="CustomerList">Olay firmanın müşteri listesine bakıyorsa listenin ekrandaki adı; bakmıyorsa null.</param>
public sealed record SmartAlertTriggerDefinition(
    string Code,
    string SubjectCode,
    string Name,
    string Description,
    string Icon,
    string CountText,
    TimeSpan? Lifetime,
    TimeSpan RepeatSilence,
    IReadOnlyList<SmartAlertParameterDefinition> Parameters,
    SmartAlertProductSelectionDefinition? ProductSelection = null,
    SmartAlertCustomerListDefinition? CustomerList = null);

/// <summary>Olayın baktığı müşteri listesinin ekrandaki adı ve açıklaması.</summary>
public sealed record SmartAlertCustomerListDefinition(string Label, string Description);

/// <summary>Ürüne bakan olayda hangi ürünlere bakılacağının seçenekleri; adları ve açıklamaları ekranda görünür.</summary>
/// <param name="Default">Bütün ürünler (ya da bütün siparişler).</param>
/// <param name="Groups">Şirketin ürün grupları (ya da onların ürünlerini içeren siparişler); yanına tek tek ürün de eklenebilir.</param>
/// <param name="OnlySelected">Yalnız tek tek seçilen ürünler (ya da onları içeren siparişler).</param>
public sealed record SmartAlertProductSelectionDefinition(
    SmartAlertProductOption Default,
    SmartAlertProductOption Groups,
    SmartAlertProductOption OnlySelected);

/// <summary>Ürün seçiminin ekrandaki bir seçeneği.</summary>
public sealed record SmartAlertProductOption(string Label, string Description);

/// <summary>
/// Otomasyonun bakacağı ürünler: firmanın elle (ya da grupla) seçtikleri ve yalnız onlara mı bakılacağı. Ürün bütün
/// varyasyonlarıyla (<see cref="ProductIds"/>) ya da yalnız bazı varyasyonlarıyla (<see cref="VariantIds"/>) seçilir.
/// </summary>
/// <param name="ProductIds">Bütün varyasyonlarıyla seçilen ürünler.</param>
/// <param name="VariantIds">Tek tek seçilen varyasyonlar.</param>
/// <param name="VariantProductIds">Tek tek seçilen varyasyonların ürünleri.</param>
public sealed record SmartAlertProductScope(
    bool OnlySelected,
    IReadOnlySet<Guid> ProductIds,
    IReadOnlySet<Guid> VariantIds,
    IReadOnlySet<Guid> VariantProductIds)
{
    /// <summary>Ürün izleniyor mu (bütünüyle ya da bir varyasyonuyla seçili); fiyat olayları ürüne bakar.</summary>
    public bool CoversProduct(Guid productId)
        => !OnlySelected || ProductIds.Contains(productId) || VariantProductIds.Contains(productId);

    /// <summary>Varyasyon izleniyor mu: ürünü bütünüyle ya da kendisi seçili; stok olayları varyasyona bakar.</summary>
    public bool CoversVariant(Guid productId, Guid variantId)
        => !OnlySelected || ProductIds.Contains(productId) || VariantIds.Contains(variantId);

    /// <summary>
    /// Siparişin satırlarından biri izleniyor mu; satırın varyasyonu bulunamadıysa yalnız ürünü bütünüyle seçiliyken izlenir.
    /// Yalnız bütün siparişlere bakılırken ürünsüz sipariş de izlenir.
    /// </summary>
    public bool CoversAny(IEnumerable<(Guid ProductId, Guid? VariantId)> lines)
        => !OnlySelected || lines.Any(l => ProductIds.Contains(l.ProductId) || l.VariantId is { } id && VariantIds.Contains(id));
}

/// <summary>Olayın firmanın değiştirebildiği sınırı.</summary>
public sealed record SmartAlertParameterDefinition(
    string Key,
    string Label,
    string Unit,
    string? Description,
    int DefaultValue,
    int MinValue,
    int MaxValue);

/// <summary>Olayın bir konu için bulduğu durum.</summary>
/// <param name="SubjectKey">Uyarının konusu; otomasyonda aynı konu için tek uyarı açık durur.</param>
/// <param name="Title">Konunun adı (ürün adı ya da sipariş).</param>
/// <param name="Detail">Ne olduğu, güncel sayılarla.</param>
/// <param name="CompanyExtensionId">Uyarının sitesi.</param>
/// <param name="IsNewEvent">
/// Yeni bir olay (ör. stok yeniden eklendi): uyarı açıksa da yeniden bildirilir. False ise yalnız uyarı açılırken bildirilir,
/// sonrası metnini yeniler.
/// </param>
public sealed record SmartAlertFinding(
    string SubjectKey,
    string Title,
    string Detail,
    Guid? CompanyExtensionId = null,
    string? LinkUrl = null,
    bool IsNewEvent = false);

/// <summary>Bildirimin başlığı ve metni.</summary>
/// <param name="Body">Telefondaki kısa metin.</param>
/// <param name="EmailBody">Maildeki metin: yakalanan konuların tamamı, satır satır.</param>
public sealed record SmartAlertNotificationText(string Title, string Body, string EmailBody);
