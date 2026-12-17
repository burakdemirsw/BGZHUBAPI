#nullable enable
using System;
using System.Collections.Generic;

namespace Application.DTOs.PushNotification;

// ══════════════════════════════════════════════════════════════
// Cihaz (Profilim > Telefon Bildirimleri)
// ══════════════════════════════════════════════════════════════

/// <summary>Tarayıcının bildirim aboneliği için sunucunun açık anahtarı.</summary>
public record PushPublicKeyResponse(string PublicKey);

/// <summary>Cihazın bildirim aboneliği (tarayıcının <c>PushSubscription</c> nesnesi); kullanıcı token'dan alınır.</summary>
public record SavePushSubscriptionRequest(string Endpoint, string P256dh, string Auth);

/// <summary>Cihazın bildirim adresi (kapatma ve deneme).</summary>
public record PushDeviceRequest(string Endpoint);

/// <summary>Deneme bildirimi bildirim servisine iletildi mi.</summary>
public record PushTestResponse(bool IsSent);

// ══════════════════════════════════════════════════════════════
// Yayın (uygulamalar) ve gönderim kuyruğu
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Uygulamanın yayınladığı bildirim. Alıcıları (şirketin tipin menüsüne yetkili, aktif
/// kullanıcıları) ve şirketin tip ayarını (bildirim, mail) yayıncı çözer; uygulama cihaz ve mail adresi bilmez.
/// </summary>
/// <param name="CompanyId">Bildirimin şirketi.</param>
/// <param name="TypeCode">Bildirim tipi (ör. MQ_NEW_QUESTION).</param>
/// <param name="Title">Başlık (en çok 120 karakter; uzunsa kısaltılır).</param>
/// <param name="Body">Metin (en çok 200 karakter; uzunsa kısaltılır).</param>
/// <param name="Url">Dokununca açılan sayfa (uygulama içi adres, / ile başlar).</param>
/// <param name="Tag">Aynı etiketli yeni bildirim telefonda öncekinin yerine geçer; boşsa her bildirim ayrı durur.</param>
/// <param name="ReferenceKeys">Bildirimin konusu olan kayıtlar (ör. soru kimlikleri); gönderim kaydına yazılır.</param>
/// <param name="RecipientUserIds">Verilirse bildirim yetkili alıcılardan yalnız bu kullanıcılara gider (kişiye özel bildirim).</param>
/// <param name="EmailBody">Mailde yazacak metin (uzun olabilir, satır sonları korunur); boşsa <paramref name="Body"/> kısaltılmadan yazılır.</param>
/// <param name="EmailRepeatMinutes">
/// 0'dan büyükse aynı tip ve <paramref name="Tag"/> için bu süre içinde aynı kişiye ikinci mail yazılmaz (cihazda yeni bildirim
/// öncekinin yerine geçer, mailde geçmez). Sık gelen haberde verilir (ör. sohbetteki her yeni mesaj).
/// </param>
public record PushNotificationMessage(
    Guid CompanyId,
    string TypeCode,
    string Title,
    string? Body,
    string Url,
    string? Tag = null,
    IReadOnlyCollection<string>? ReferenceKeys = null,
    IReadOnlyCollection<Guid>? RecipientUserIds = null,
    string? EmailBody = null,
    int EmailRepeatMinutes = 0);

/// <summary>Şirkette bir tipin geçerli durumu: bildirim ve mail açık mı, ayarın değeri (şirket değeri, yoksa tipin varsayılanı).</summary>
public record PushNotificationTypeState(bool IsPushEnabled, bool IsEmailEnabled, int? ParameterValue)
{
    /// <summary>Haber en az bir yoldan gidiyor; kapalıysa uygulama bildirimi hiç hazırlamaz.</summary>
    public bool IsEnabled => IsPushEnabled || IsEmailEnabled;
}

/// <summary>Kuyruktaki gönderim: aynı bildirim, alıcıların bildirim açık bütün cihazlarına gider.</summary>
public record PushJob(IReadOnlyCollection<Guid> UserIds, string Title, string Body, string Url, string? Tag);

// ══════════════════════════════════════════════════════════════
// Tip tanımları (uygulamaların kodunda)
// ══════════════════════════════════════════════════════════════

/// <summary>Tipin ayarının veri tipleri.</summary>
public static class PushNotificationParameterDataTypes
{
    public const string Int = "int";

    /// <summary>Açık / kapalı; değer 1 / 0 olarak tutulur.</summary>
    public const string Bool = "bool";
}

/// <summary>Tipin şirkette değiştirilebilen tek ayarı (ör. "Kaç saat önce").</summary>
public record PushNotificationParameterDefinition(
    string Label,
    string? Description,
    string DataType,
    int DefaultValue,
    int? MinValue = null,
    int? MaxValue = null)
{
    public static PushNotificationParameterDefinition Int(string label, string? description, int defaultValue, int minValue, int maxValue) =>
        new(label, description, PushNotificationParameterDataTypes.Int, defaultValue, minValue, maxValue);

    public static PushNotificationParameterDefinition Bool(string label, string? description, bool defaultValue) =>
        new(label, description, PushNotificationParameterDataTypes.Bool, defaultValue ? 1 : 0, 0, 1);
}

/// <summary>Uygulamanın tanımladığı bildirim tipi; API açılırken dbo.PushNotificationTypes'a yazılır.</summary>
/// <param name="Code">Sabit kod (ör. MQ_NEW_QUESTION).</param>
/// <param name="Name">Ekranda görünen ad.</param>
/// <param name="Description">Ne zaman gittiği, müşterinin diliyle.</param>
/// <param name="MenuUrl">Alıcının rolünde olması gereken menü.</param>
/// <param name="IsDefaultEnabled">Şirket seçim yapmadıysa açık mı.</param>
/// <param name="SortOrder">Uygulama içindeki sırası.</param>
/// <param name="Parameter">Varsa tipin ayarı.</param>
/// <param name="SupportsEmail">
/// Şirket bu bildirimi mail olarak da alabilir (varsayılan kapalı, Bildirimler bölümünden açılır). Her bildirim alıcı başına bir
/// maildir: çok sık giden tipte açılacaksa <see cref="PushNotificationMessage.EmailRepeatMinutes"/> verilir.
/// </param>
public record PushNotificationTypeDefinition(
    string Code,
    string Name,
    string Description,
    string MenuUrl,
    bool IsDefaultEnabled,
    int SortOrder,
    PushNotificationParameterDefinition? Parameter = null,
    bool SupportsEmail = false);

// ══════════════════════════════════════════════════════════════
// Şirket ayarları (Bildirim Ayarları)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Şirketin bildirim ayarları. <see cref="CompanyId"/> boşsa kullanıcının şirketi; başka şirketi yalnız Sistem Yöneticisi
/// görür. <see cref="AppCode"/> verilirse yalnız o uygulamanın tipleri döner (uygulamanın kendi ayar sayfası).
/// </summary>
public record PushNotificationSettingsRequest(Guid? CompanyId = null, string? AppCode = null);

/// <param name="EmailDailyLimit">Şirkete 24 saatte yazılan en çok bildirim maili; dolunca yalnız bildirim gider.</param>
public record PushNotificationSettingsResponse(Guid CompanyId, List<PushNotificationAppSettingsResponse> Apps, int EmailDailyLimit);

public record PushNotificationAppSettingsResponse(string AppCode, string AppName, List<PushNotificationTypeSettingResponse> Types);

/// <summary>
/// Tip ve şirketin seçimi. <see cref="IsCustomized"/> false ise şirket seçim yapmamıştır, varsayılan geçer.
/// <see cref="IsEnabled"/> bildirimin, <see cref="IsEmailEnabled"/> mailin anahtarıdır; ikisi birbirinden bağımsızdır.
/// </summary>
public record PushNotificationTypeSettingResponse(
    string Code,
    string Name,
    string? Description,
    bool IsEnabled,
    bool IsDefaultEnabled,
    bool IsCustomized,
    PushNotificationParameterResponse? Parameter,
    bool SupportsEmail,
    bool IsEmailEnabled);

/// <summary>Tipin ayarı ve şirketteki değeri (<see cref="Value"/>: şirket değeri, yoksa varsayılan).</summary>
public record PushNotificationParameterResponse(
    string Label,
    string? Description,
    string DataType,
    int DefaultValue,
    int? MinValue,
    int? MaxValue,
    int Value);

/// <summary>Şirketin seçimlerini kaydeder; listede olmayan tip değişmez.</summary>
public record SavePushNotificationSettingsRequest(Guid? CompanyId, List<PushNotificationTypeSettingRequest> Settings);

/// <summary>
/// Bir tipin seçimi; <see cref="ParameterValue"/> boşsa tipin varsayılanı geçer. <see cref="IsEmailEnabled"/> bildirimin mail
/// olarak da gidip gitmeyeceğidir: boşsa mail seçimi değişmez, maili olmayan tipte yok sayılır.
/// </summary>
public record PushNotificationTypeSettingRequest(string Code, bool IsEnabled, int? ParameterValue = null, bool? IsEmailEnabled = null);
