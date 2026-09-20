using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Ai.Application.Services;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Pazaryeri function tool'larının seçimi ve çalıştırılması.
/// Nebim dışındaki extension tool tanımları kod içinde hardcoded'dır.
/// </summary>
public interface IMarketplaceToolRouter
{
    /// <summary>
    /// Verilen extension kodu için OpenAI function tool tanımlarını döner.
    /// </summary>
    IReadOnlyList<OpenAiTool> GetTools(string providerCode);

    /// <summary>
    /// Tool adının pazaryeri router'ı tarafından çalıştırılabilir olup olmadığını bildirir.
    /// </summary>
    bool CanHandle(string toolName);

    /// <summary>
    /// Pazaryeri tool'unu çalıştırır.
    /// </summary>
    Task<MarketplaceToolResult> ExecuteToolAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken = default);
}
