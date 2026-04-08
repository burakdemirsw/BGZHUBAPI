using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Enums;

namespace Application.Services.Settings;

/// <summary>
/// E-posta şablon dosyalarını yönetir: başlatma, okuma ve placeholder değiştirme.
/// Şablonlar ProgramData/SellenticAI/EmailTemplates altında .txt olarak tutulur.
/// </summary>
public interface IEmailTemplateService
{
    /// <summary>
    /// Şablon dosyalarını ProgramData/SellenticAI/EmailTemplates klasörüne kopyalar.
    /// Uygulama başlatıldığında çağrılmalıdır.
    /// </summary>
    Task InitializeTemplatesAsync();

    /// <summary>
    /// Belirtilen şablon türünü diskten okur ve placeholder'ları verilen değerlerle değiştirir.
    /// </summary>
    /// <param name="templateType">Şablon türü.</param>
    /// <param name="placeholders">Değiştirilecek placeholder → değer eşlemeleri (ör. { "UserName", "Ahmet" }).</param>
    /// <returns>İşlenmiş HTML içeriği.</returns>
    Task<string> GetRenderedTemplateAsync(EmailTemplateType templateType, Dictionary<string, string> placeholders);
}
