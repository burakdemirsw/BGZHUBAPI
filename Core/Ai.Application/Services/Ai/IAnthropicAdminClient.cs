#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Claude kuruluşunun yönetimi (çalışma alanı, harcama). Hata durumunda AppException (AI_047) atar; istekler tekrar
/// denenmez, çünkü tekrar edilen açma isteği ikinci bir alan oluşturur.
/// </summary>
public interface IAnthropicAdminClient
{
    /// <summary>Kuruluş anahtarı tanımlı mı.</summary>
    bool IsConfigured { get; }

    Task<ClaudeWorkspace> CreateWorkspaceAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Alan var ve arşivlenmemiş mi.</summary>
    Task<bool> IsWorkspaceActiveAsync(string workspaceId, CancellationToken cancellationToken = default);

    /// <summary>Kuruluş anahtarı bu alan adına istek gönderebiliyor mu (ücretsiz bir sorguyla denenir).</summary>
    Task<bool> CanSendToWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default);

    /// <summary>Alana verilen andan bugüne yazılan maliyet (USD).</summary>
    Task<decimal> GetWorkspaceCostAsync(string workspaceId, DateTime fromUtc, CancellationToken cancellationToken = default);
}

public sealed record ClaudeWorkspace(string Id, string Name);
