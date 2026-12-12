using System;
using System.Threading;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Extension HTTP istek log context bilgisini AsyncLocal ile taşır.
/// </summary>
public class ExtensionRequestLogContextAccessor : IExtensionRequestLogContextAccessor
{
    private static readonly AsyncLocal<ExtensionRequestLogContextHolder?> CurrentHolder = new();

    // Tool context'inden ayrı tutulur: router'lar her çağrıda Set/Clear yapar, konuşma ise tur boyunca sabittir.
    private static readonly AsyncLocal<Guid?> CurrentConversationId = new();

    public ExtensionRequestLogContext? Current => CurrentHolder.Value?.Context;

    public void Set(Guid companyId, string providerCode, string toolName, string? toolType = null)
    {
        CurrentHolder.Value = new ExtensionRequestLogContextHolder
        {
            Context = new ExtensionRequestLogContext(
                companyId,
                providerCode,
                toolName,
                toolType ?? ExtensionToolTypes.FromToolName(toolName),
                CurrentConversationId.Value)
        };
    }

    public void Clear()
    {
        CurrentHolder.Value = null;
    }

    public IDisposable BeginConversationScope(Guid conversationId)
    {
        var previous = CurrentConversationId.Value;
        CurrentConversationId.Value = conversationId;
        return new ConversationScope(previous);
    }

    private sealed class ExtensionRequestLogContextHolder
    {
        public ExtensionRequestLogContext? Context { get; init; }
    }

    private sealed class ConversationScope(Guid? previous) : IDisposable
    {
        public void Dispose() => CurrentConversationId.Value = previous;
    }
}
