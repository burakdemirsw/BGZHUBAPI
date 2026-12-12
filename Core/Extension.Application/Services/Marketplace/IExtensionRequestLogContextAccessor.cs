using System;
using Extension.Domain.Entities;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Extension HTTP isteklerinin loglanması için çağrı bağlamını taşır.
/// </summary>
public interface IExtensionRequestLogContextAccessor
{
    ExtensionRequestLogContext? Current { get; }

    /// <summary>
    /// Geçerli async akış için context bilgisini ayarlar. Açık bir konuşma kapsamı varsa ConversationId context'e eklenir.
    /// Yalnız yazma işlemleri loglanır; <paramref name="toolType"/> verilmezse tip işlemin adından çözülür
    /// (<see cref="ExtensionToolTypes.FromToolName"/>).
    /// </summary>
    void Set(Guid companyId, string providerCode, string toolName, string? toolType = null);

    /// <summary>
    /// Geçerli async akıştaki context bilgisini temizler. Konuşma kapsamına dokunmaz.
    /// </summary>
    void Clear();

    /// <summary>
    /// Dispose edilene kadar bu async akışta yapılan tüm extension çağrılarını verilen konuşmaya bağlar.
    /// </summary>
    IDisposable BeginConversationScope(Guid conversationId);
}

/// <summary>
/// Extension tool çalıştırma bağlamı.
/// </summary>
public sealed record ExtensionRequestLogContext(Guid CompanyId, string ProviderCode, string ToolName, string ToolType, Guid? ConversationId);
