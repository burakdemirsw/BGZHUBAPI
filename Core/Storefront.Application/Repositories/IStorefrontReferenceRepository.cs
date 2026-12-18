using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.Repositories;

/// <summary>
/// Ana sistem tablolarından (Users, CompanyExtensions, ExtensionDefinitions) salt okunur bilgiler.
/// Yazma ana sistemin işidir.
/// </summary>
public interface IStorefrontReferenceRepository
{
    /// <summary>Kullanıcının bağlı olduğu şirket; kullanıcı yoksa ya da şirketsizse null.</summary>
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcıların görünen adı ("Ad Soyad"); bulunamayan kullanıcı sözlükte yer almaz.</summary>
    Task<Dictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>Şirketin engelli olmayan kullanıcıları (ada göre); sohbet yalnız bunlara atanabilir.</summary>
    Task<List<StorefrontAssigneeResponse>> GetAssigneesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin verilen sağlayıcı kodlarındaki eklentileri: widget'ın bağlanabileceği siteler, SMS terminalleri.</summary>
    Task<List<StorefrontSourceOptionResponse>> GetSourceExtensionsAsync(Guid companyId, IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Eklentinin sağlayıcı kodu, StorefrontCodes.SourceProviders yazımıyla ("ticimax", "ikas"); eklenti yoksa null. Veritabanında
    /// kod "İkas" gibi yazılmış olabilir: SQL eşleştirir ama C# eşleştirmez, bu yüzden kodlar burada düzeltilerek döner.
    /// </summary>
    Task<string?> GetExtensionCodeAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Eklenti tanımı (kimliği ve sağlayıcı kodu); eklenti yoksa ya da kapalıysa null.</summary>
    Task<StorefrontExtensionRef?> GetEnabledExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Koda göre aktif eklenti tanımı (şirkette kayıtlı olması gerekmez); tanım yoksa null.</summary>
    Task<StorefrontExtensionRef?> FindExtensionDefinitionAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen sağlayıcı kodlarındaki aktif eklenti tanımlarının görseli (Eklenti Tanımları), düzeltilmiş koda göre ("ikas");
    /// görseli olmayan tanım sözlükte yer almaz.
    /// </summary>
    Task<Dictionary<string, string>> GetExtensionPhotosAsync(IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün dizini senkronlanacak eklentiler: aktif widget'ı olan şirketlerin ve Sosyal Medya AI Asistanı'nın ürün sitesi olarak
    /// seçilen, açık ve desteklenen eklentiler.
    /// companyId verilirse yalnız o şirket.
    /// </summary>
    Task<List<StorefrontCatalogTarget>> GetCatalogTargetsAsync(IReadOnlyCollection<string> providerCodes, Guid? companyId = null, CancellationToken cancellationToken = default);
}
