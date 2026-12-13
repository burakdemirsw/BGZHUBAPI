using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.CompanyAiKey;

namespace Ai.Application.Services;

/// <summary>
/// Şirketin OpenAI projesini ve API anahtarını yönetir (yalnız Sistem Yöneticisi). Anahtarın açık değeri hiçbir yanıtta
/// yer almaz.
/// </summary>
public interface ICompanyAiKeyService
{
    /// <summary>Şirketin anahtar durumu; OpenAI'a gidilmez.</summary>
    Task<CompanyAiKeyResponse> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirkete OpenAI projesi (yoksa) ve anahtar açar, anahtarı kullanıma alır.</summary>
    Task<CompanyAiKeyResponse> CreateAsync(Guid companyId, CreateCompanyAiKeyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Aynı projede yeni anahtar açar, eskisini OpenAI'da geçersiz kılar.</summary>
    Task<CompanyAiKeyResponse> RenewAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin kendi anahtarını kullanıma alır ya da ortak anahtara döner; anahtar silinmez.</summary>
    Task<CompanyAiKeyResponse> SetEnabledAsync(Guid companyId, SetCompanyAiKeyEnabledRequest request, CancellationToken cancellationToken = default);

    /// <summary>Anahtarı OpenAI'da geçersiz kılar ve siler; proje harcama geçmişiyle kalır.</summary>
    Task<CompanyAiKeyResponse> DeleteAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Bu ayki harcama ve limit (OpenAI'dan okunur).</summary>
    Task<CompanyAiKeyUsageResponse> GetUsageAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Projenin aylık harcama limitini koyar, değiştirir ya da kaldırır.</summary>
    Task<CompanyAiKeyUsageResponse> SetLimitAsync(Guid companyId, SetCompanyAiKeyLimitRequest request, CancellationToken cancellationToken = default);
}
