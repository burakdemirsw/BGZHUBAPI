using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;
using OrderSms.Domain.Entities.ReadOnly;

namespace OrderSms.Application.Repositories;

/// <summary>Eklentinin uygulamanın ihtiyaç duyduğu bilgileri.</summary>
/// <param name="IsUsable">Eklenti şirkette açık ve tanımı aktif mi.</param>
/// <param name="IsConnectionReady">Bağlantı testi açısından hazır mı; testi olmayan eklentide (SMS terminali) hep true.</param>
/// <param name="IsConnectionTestPassed">Son bağlantı testinin sonucu; test edilmediyse null.</param>
public sealed record OrderSmsCompanyExtensionInfo(
    Guid CompanyExtensionId,
    Guid CompanyId,
    Guid ExtensionId,
    string Code,
    string Name,
    string CategoryCode,
    bool IsUsable,
    bool IsConnectionReady,
    bool? IsConnectionTestPassed);

/// <summary>
/// Ana sistem tablolarından (Users, Companies, CompanyExtensions, CompanyExtensionWebhooks, ExtensionWebhookEvents, ExtensionDefinitions) ve Web Sitesi AI
/// Asistanı'nın ayarından (StorefrontWidgets) salt okunur bilgiler. Yazma onların işidir.
/// </summary>
public interface IOrderSmsReferenceRepository
{
    /// <summary>Kullanıcının bağlı olduğu şirket; kullanıcı yoksa ya da şirketsizse null.</summary>
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin adı ({BrandName}); şirket yoksa null.</summary>
    Task<string?> GetCompanyNameAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şirketin verilen kategorideki eklentileri. <paramref name="supportedCodes"/> verilirse yalnız o kodlar
    /// desteklenen sayılır (<see cref="OrderSmsExtensionOption.IsSupported"/>); verilmezse hepsi desteklenir.
    /// </summary>
    Task<List<OrderSmsExtensionOption>> GetExtensionOptionsAsync(
        Guid companyId,
        string categoryCode,
        IReadOnlyCollection<string>? supportedCodes,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen kategoride aktif, desteklenen (<paramref name="supportedCodes"/>) ama şirkete henüz eklenmemiş eklenti
    /// tanımları.
    /// </summary>
    Task<List<OrderSmsAddableExtension>> GetAddableExtensionsAsync(
        Guid companyId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
        CancellationToken cancellationToken = default);

    /// <summary>Şirket eklentisinin kodu, adı ve kullanılabilirliği; yoksa null.</summary>
    Task<OrderSmsCompanyExtensionInfo?> GetCompanyExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Eklenti bağlantısının bildirim (webhook) bilgileri oluşturulmuş mu.</summary>
    Task<bool> IsWebhookConfiguredAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Eklenti bağlantısının bildirim kaydı (adres anahtarı) var mı. Adresleri siteye bizim kaydettiğimiz sitelerde (ikas, Shopify) kullanıcı
    /// adı / şifre yoktur; kayıt adresler ilk kez kaydedilirken oluşur.
    /// </summary>
    Task<bool> HasWebhookTokenAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin eklentilerinden gelen, verilen türlerdeki bildirimler (izlenmeyen sorgu; sıralama ve sayfalama çağırandadır).</summary>
    IQueryable<OrderSmsExtensionWebhookEventRef> GetExtensionWebhookEvents(Guid companyId, IReadOnlyCollection<string> resources);

    /// <summary>
    /// Web Sitesi AI Asistanı'nın bu siteye yazdığı siparişlerin kaynağı; firma kaynak seçmediyse ya da asistan bu siteye
    /// bağlı değilse null.
    /// </summary>
    Task<string?> GetAssistantOrderSourceAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Uygulamadaki aktif kargo firmaları; şirkette açık olanlar önce.</summary>
    Task<List<OrderSmsCargoOption>> GetCargoOptionsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Eklenti tanımlarının adları (Id → Name).</summary>
    Task<Dictionary<Guid, string>> GetExtensionNamesAsync(IReadOnlyCollection<Guid> extensionIds, CancellationToken cancellationToken = default);

    /// <summary>Kargo eklentisi (kargo kategorisinde, tanımı aktif) şirkette açıksa tanımı; değilse null.</summary>
    Task<OrderSmsExtensionRef?> GetEnabledCargoAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// SMS gönderilecek şirketler: uygulama açık, e-ticaret sitesi ve SMS terminali şirkette açık. companyId verilirse yalnız
    /// o şirket (uygulama kapalı olsa da; elle tarama için).
    /// </summary>
    Task<List<OrderSmsDispatchTarget>> GetDispatchTargetsAsync(Guid? companyId = null, CancellationToken cancellationToken = default);
}
