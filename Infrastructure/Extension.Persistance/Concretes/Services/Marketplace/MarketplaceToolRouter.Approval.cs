using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Onay kapısından geçen tool'lar: ilk çağrı yalnız özet döner, iş kullanıcı sonraki mesajında onaylayınca yapılır
/// (<c>MarketplaceChangeChatTool</c>). Yeni tool buraya, gönderilmeden görülebilen hatayı bulan denetimiyle eklenir.
/// </summary>
public partial class MarketplaceToolRouter
{
    private delegate Task<string?> ChangeErrorFinder(Guid companyId, string argumentsJson, CancellationToken cancellationToken);

    private Dictionary<string, ChangeErrorFinder>? _approvalTools;

    private Dictionary<string, ChangeErrorFinder> ApprovalTools => _approvalTools ??= new(StringComparer.OrdinalIgnoreCase)
    {
        [IkasRunApiChangeTool] = (_, argumentsJson, _) => Task.FromResult(
            _ikasMcpService.FindChangeError(DeserializeOrDefault<IkasMcpRequest>(argumentsJson) ?? new IkasMcpRequest())),
        [TrendyolSendInvoiceLinkTool] = FindTrendyolInvoiceLinkErrorAsync
    };

    /// <inheritdoc />
    public bool RequiresApproval(string toolName) => ApprovalTools.ContainsKey(toolName);

    /// <inheritdoc />
    public Task<string?> FindChangeErrorAsync(Guid companyId, string toolName, string argumentsJson, CancellationToken cancellationToken = default)
        => ApprovalTools.TryGetValue(toolName, out var find)
            ? find(companyId, argumentsJson, cancellationToken)
            : Task.FromResult<string?>(null);
}
