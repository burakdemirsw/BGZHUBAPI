#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>Şirketin Claude isteğinin kendi çalışma alanına yazılıp yazılmayacağını söyler.</summary>
public interface ICompanyClaudeRouter
{
    /// <summary>Şirketin açık alanı; yoksa, kapalıysa ya da az önce reddedildiyse null (ortak anahtar kullanılır).</summary>
    Task<ClaudeRoute?> FindRouteAsync(Guid? companyId, CancellationToken cancellationToken = default);

    /// <summary>Claude alanı kabul etmedi: kaydedilir ve alan kısa süre denenmez.</summary>
    Task MarkRejectedAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin alanı değişince bu sunucudaki önbelleği temizler; diğer sunucular süre dolunca görür.</summary>
    void Invalidate(Guid companyId);
}

/// <summary>Alana gidecek isteğin anahtarı, adresi ve alan kimliği.</summary>
public sealed record ClaudeRoute(string ApiKey, string BaseUrl, string WorkspaceId)
{
    // Kayıt loga yazılırsa anahtar görünmesin
    public override string ToString() => $"{nameof(ClaudeRoute)} {{ {nameof(WorkspaceId)} = {WorkspaceId} }}";
}
