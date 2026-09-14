using System;

namespace Application.Services.Marketplace;

/// <summary>
/// Extension HTTP isteklerinin loglanması için çağrı bağlamını taşır.
/// </summary>
public interface IExtensionRequestLogContextAccessor
{
    ExtensionRequestLogContext? Current { get; }

    /// <summary>
    /// Geçerli async akış için context bilgisini ayarlar.
    /// </summary>
    void Set(Guid companyId, string providerCode, string toolName);

    /// <summary>
    /// Geçerli async akıştaki context bilgisini temizler.
    /// </summary>
    void Clear();
}

/// <summary>
/// Extension tool çalıştırma bağlamı.
/// </summary>
public sealed record ExtensionRequestLogContext(Guid CompanyId, string ProviderCode, string ToolName);
