using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Sağlayıcıya özel dosyalarda tanımlanan ek tool setlerinin ortak yapısı.
/// </summary>
public partial class MarketplaceToolRouter
{
    /// <summary>
    /// Bir sağlayıcının ek tool'ları: tanımlar (modele sunulur) ve yürütme. Tool adı tanımlardan okunur, ayrı liste tutulmaz.
    /// </summary>
    private sealed class ProviderToolSet
    {
        private readonly HashSet<string> _names;
        private readonly Func<Guid, string, string, CancellationToken, Task<MarketplaceToolResult>> _execute;

        public ProviderToolSet(
            string providerCode,
            IReadOnlyList<OpenAiTool> tools,
            Func<Guid, string, string, CancellationToken, Task<MarketplaceToolResult>> execute)
        {
            ProviderCode = providerCode;
            Tools = tools;
            _execute = execute;
            _names = new HashSet<string>(tools.Select(tool => tool.Name), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Router'ın kanonik sağlayıcı kodu (ProviderCodeAliases değeri).</summary>
        public string ProviderCode { get; }

        public IReadOnlyList<OpenAiTool> Tools { get; }

        public bool Contains(string toolName) => _names.Contains(toolName);

        public Task<MarketplaceToolResult> ExecuteAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
            => _execute(companyId, toolName, payload, cancellationToken);
    }

    /// <summary>
    /// Function tool tanımı kurar; açıklamanın sonuna sağlayıcının gerekli ayarları eklenir.
    /// </summary>
    private static OpenAiTool BuildTool(
        string name,
        string description,
        string credentialHint,
        Dictionary<string, OpenAiPropertyDefinition> properties,
        List<string>? required = null)
        => new()
        {
            Type = "function",
            Name = name,
            Description = $"{description} {credentialHint}",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = properties,
                Required = required ?? []
            }
        };
}
