using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Repositories;

/// <summary>Eklentinin uygulamanın ihtiyaç duyduğu bilgileri.</summary>
/// <param name="Code">Eklentinin normalize edilmiş kodu (küçük harf).</param>
/// <param name="IsUsable">Eklenti şirkette açık ve tanımı aktif mi.</param>
/// <param name="IsConnectionReady">Bağlantı testi açısından hazır mı; testi olmayan eklentide (SMS terminali) hep true.</param>
/// <param name="IsConnectionTestPassed">Son bağlantı testinin sonucu; test edilmediyse null.</param>
public sealed record CartReminderCompanyExtensionInfo(
    Guid CompanyExtensionId,
    Guid CompanyId,
    string Code,
    string Name,
    string CategoryCode,
    bool IsUsable,
    bool IsConnectionReady,
    bool? IsConnectionTestPassed);

/// <summary>Ana sistem tablolarından (Users, Companies, CompanyExtensions, ExtensionDefinitions) salt okunur bilgiler.</summary>
public interface ICartReminderReferenceRepository
{
    /// <summary>Kullanıcının bağlı olduğu şirket; kullanıcı yoksa ya da şirketsizse null.</summary>
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin adı ({BrandName}); şirket yoksa null.</summary>
    Task<string?> GetCompanyNameAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin verilen kategorideki eklentileri; <paramref name="supportedCodes"/>'ta olmayanlar desteklenmez olarak işaretlenir.</summary>
    Task<List<CartReminderExtensionOption>> GetExtensionOptionsAsync(
        Guid companyId, string categoryCode, IReadOnlyCollection<string> supportedCodes, CancellationToken cancellationToken = default);

    /// <summary>Verilen kategoride aktif, desteklenen ama şirkete henüz eklenmemiş eklenti tanımları.</summary>
    Task<List<CartReminderAddableExtension>> GetAddableExtensionsAsync(
        Guid companyId, string categoryCode, IReadOnlyCollection<string> supportedCodes, CancellationToken cancellationToken = default);

    /// <summary>Şirket eklentisinin kodu, adı ve kullanılabilirliği; yoksa null.</summary>
    Task<CartReminderCompanyExtensionInfo?> GetCompanyExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hatırlatma gönderilecek şirketler: uygulama açık, site ve SMS terminali şirkette açık. <paramref name="companyId"/> verilirse
    /// yalnız o şirket (uygulama kapalı olsa da; elle gönderim için).
    /// </summary>
    Task<List<CartReminderTarget>> GetTargetsAsync(Guid? companyId = null, CancellationToken cancellationToken = default);
}
