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

    /// <summary>
    /// Tool, kullanıcı özetini görüp onaylamadan çalıştırılmamalı mı. Onayı çağıran denetler; <see cref="ExecuteToolAsync"/>
    /// işi doğrudan yapar.
    /// </summary>
    bool RequiresApproval(string toolName);

    /// <summary>
    /// Onay isteyen tool'un isteğindeki, gönderilmeden görülebilen hata (kaydı okuyup bakabilir, değiştirmez); yoksa null.
    /// Hata fırlatılmaz, metin olarak döner.
    /// </summary>
    Task<string?> FindChangeErrorAsync(Guid companyId, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <summary>Onay isteyen tool'ların ortak parametresi.</summary>
public static class MarketplaceChangeApproval
{
    /// <summary>Kullanıcının onayladığı özetin kimliği; ilk çağrıda boştur.</summary>
    public const string ChangeIdArgument = "changeId";
}
