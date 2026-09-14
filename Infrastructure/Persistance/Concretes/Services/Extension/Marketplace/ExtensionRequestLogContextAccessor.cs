using System;
using System.Threading;
using Application.Services.Marketplace;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Extension HTTP istek log context bilgisini AsyncLocal ile taşır.
/// </summary>
public class ExtensionRequestLogContextAccessor : IExtensionRequestLogContextAccessor
{
    private static readonly AsyncLocal<ExtensionRequestLogContextHolder?> CurrentHolder = new();

    public ExtensionRequestLogContext? Current => CurrentHolder.Value?.Context;

    public void Set(Guid companyId, string providerCode, string toolName)
    {
        CurrentHolder.Value = new ExtensionRequestLogContextHolder
        {
            Context = new ExtensionRequestLogContext(companyId, providerCode, toolName)
        };
    }

    public void Clear()
    {
        CurrentHolder.Value = null;
    }

    private sealed class ExtensionRequestLogContextHolder
    {
        public ExtensionRequestLogContext? Context { get; init; }
    }
}
