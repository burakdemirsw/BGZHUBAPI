#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;

namespace Application.Services
{
    /// <summary>
    /// Telefon / tarayıcı bildirimlerinin cihaz tarafı (Web Push): kullanıcı kendi cihazında bildirimleri açar, kapatır,
    /// dener; kuyruktaki bildirimler cihazlara buradan gider. Kime ne gideceğine <see cref="IPushNotificationPublisher"/>
    /// karar verir.
    /// </summary>
    public interface IPushNotificationService
    {
        /// <summary>Sunucunun açık anahtarı; ilk çağrıda anahtar oluşturulur.</summary>
        Task<PushPublicKeyResponse> GetPublicKeyAsync();

        /// <summary>Cihazı kullanıcıya bağlar; cihazın önceki kaydı (başka kullanıcınınki de) silinir.</summary>
        Task SaveAsync(Guid userId, SavePushSubscriptionRequest request);

        /// <summary>Kullanıcının bu cihazında bildirimleri kapatır; kayıt yoksa bir şey yapmaz.</summary>
        Task RemoveAsync(Guid userId, string? endpoint);

        /// <summary>Kullanıcının bütün cihazlarında bildirimleri kapatır (şifresi sıfırlanınca).</summary>
        Task RemoveAllAsync(Guid userId);

        /// <summary>Kullanıcının bu cihazına deneme bildirimi gönderir; cihaz kayıtlı değilse 404.</summary>
        Task<PushTestResponse> SendTestAsync(Guid userId, string? endpoint);

        /// <summary>Bildirimi alıcıların cihazlarına gönderir (arka plan, <see cref="IPushQueue"/>).</summary>
        Task DeliverAsync(PushJob job, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Gönderilecek bildirimlerin bellekteki kuyruğu. Kalıcı değildir: API yeniden başlarken sıradaki bildirim
    /// kaybolabilir.
    /// </summary>
    public interface IPushQueue
    {
        void Enqueue(PushJob job);
    }

    /// <summary>
    /// Gönderilecek bildirim SMS'lerinin bellekteki kuyruğu (yayınlayan iş SMS firmasını beklemez). Kalıcı değildir: API yeniden
    /// başlarken sıradaki SMS kaybolabilir.
    /// </summary>
    public interface INotificationSmsQueue
    {
        void Enqueue(NotificationSmsJob job);
    }

    /// <summary>
    /// Uygulamaların bildirim yayınladığı tek giriş noktası. Tipin sistemde ve şirkette açık olup olmadığını, alıcıları
    /// (şirketin tipin menüsüne yetkili, aktif kullanıcıları) yayıncı çözer; bildirim hepsinin uygulama içindeki
    /// listesine (zil simgesi), ayrıca bildirimi açılmış cihazlarına gider. Şirket tipin mailini açtıysa aynı haber alıcılara mail
    /// olarak da yazılır, SMS'ini açtıysa alıcılardan telefonu kayıtlı olanlara uygulamanın SMS terminaliyle SMS gider; bildirimi
    /// kapatıp yalnız mail ya da SMS almak da olur.
    /// </summary>
    public interface IPushNotificationPublisher
    {
        /// <summary>Tipin şirketteki durumu; tip yoksa ya da sistemde kapalıysa kapalı döner.</summary>
        Task<PushNotificationTypeState> GetTypeStateAsync(Guid companyId, string typeCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Bildirimi yayınlar: tip şirkette kapalıysa ya da alıcı yoksa bir şey yapmaz; yoksa gönderim kaydı yazılır. Bildirim
        /// açıksa alıcıların uygulama içindeki listesine (<see cref="INotificationInboxService"/>) eklenir ve kuyruğa girer, mail
        /// açıksa mail kuyruğuna (<see cref="IMailOutbox"/>), SMS açıksa SMS kuyruğuna (<see cref="INotificationSmsQueue"/>) yazılır.
    /// Alıcı sayısını döner.
        /// </summary>
        Task<int> PublishAsync(PushNotificationMessage message, CancellationToken cancellationToken = default);

        /// <summary>Verilen kayıtlardan bu tipte daha önce bildirimi yayınlanmış olanlar (tekrar göndermemek için).</summary>
        Task<IReadOnlySet<string>> GetPublishedReferenceKeysAsync(Guid companyId, string typeCode, IReadOnlyCollection<string> referenceKeys,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Bir uygulamanın bildirim tipleri. Her uygulama bir tane kaydeder (DI: <c>IPushNotificationTypeProvider</c>); tipler API
    /// açılırken dbo.PushNotificationTypes'a yazılır. Yeni uygulama yalnız kendi sağlayıcısını ekler.
    /// </summary>
    public interface IPushNotificationTypeProvider
    {
        /// <summary>Uygulama Tanımları'ndaki uygulama kodu (ör. MARKETPLACE_QUESTIONS).</summary>
        string AppCode { get; }

        /// <summary>Bildirim Ayarları'nda uygulamanın başlığı.</summary>
        string AppName { get; }

        /// <summary>Uygulamanın ekranda sırası.</summary>
        int SortOrder { get; }

        IReadOnlyList<PushNotificationTypeDefinition> Types { get; }
    }

    /// <summary>
    /// Şirketin bildirim ayarları (Bildirim Ayarları ekranı): tip bazında bildirim, mail ve SMS aç / kapat, ayar değeri, uygulama
    /// başına bildirim SMS'lerinin terminali. Kullanıcı kendi
    /// şirketininkini, Sistem Yöneticisi her şirketinkini görür ve değiştirir.
    /// </summary>
    public interface IPushNotificationSettingService
    {
        Task<PushNotificationSettingsResponse> GetAsync(Guid userId, PushNotificationSettingsRequest request, CancellationToken cancellationToken = default);

        Task<PushNotificationSettingsResponse> SaveAsync(Guid userId, SavePushNotificationSettingsRequest request, CancellationToken cancellationToken = default);

        /// <summary>Uygulamaların kodda tanımlı tiplerini dbo.PushNotificationTypes'a yazar (API açılırken).</summary>
        Task SyncTypesAsync(CancellationToken cancellationToken = default);
    }
}
