using System;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Belirli bir IntegrationUser için zorunlu IntegrationProperty alanlarının dolu olup olmadığını doğrular.
/// </summary>
public interface IIntegrationPropertyValidationService
{
    /// <summary>
    /// IntegrationUser için zorunlu property key'lerinin (Xml_Url, Web_Servis_Kodu, Alan_Adı, Kargo_Firma_Id) dolu olup olmadığını kontrol eder.
    /// </summary>
    /// <returns>Tüm alanlar doluysa başarılı, eksik alan varsa hata mesajı içeren sonuç.</returns>
    Task<IntegrationPropertyValidationResult> ValidateRequiredPropertiesAsync(Guid integrationUserId, Guid companyId);
}

/// <summary>
/// IntegrationProperty doğrulama sonucu.
/// </summary>
public record IntegrationPropertyValidationResult(
    bool IsValid,
    string? ErrorMessage);
