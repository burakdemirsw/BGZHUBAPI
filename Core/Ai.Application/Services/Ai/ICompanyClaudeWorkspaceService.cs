using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.CompanyClaudeWorkspace;

namespace Ai.Application.Services;

/// <summary>Şirketin Claude çalışma alanını yönetir (yalnız Sistem Yöneticisi).</summary>
public interface ICompanyClaudeWorkspaceService
{
    /// <summary>Alanın durumu; Claude'a gidilmez.</summary>
    Task<CompanyClaudeWorkspaceResponse> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Claude'da şirket adına alan açar ve şirketin isteklerini oraya geçirir. Alan panelden arşivlendiyse yenisi açılır.</summary>
    Task<CompanyClaudeWorkspaceResponse> CreateAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin istekleri kendi alanına mı, ortak anahtara mı yazılsın; alan silinmez.</summary>
    Task<CompanyClaudeWorkspaceResponse> SetEnabledAsync(Guid companyId, SetCompanyClaudeWorkspaceEnabledRequest request, CancellationToken cancellationToken = default);

    /// <summary>Bu ayki harcama (Claude'dan okunur).</summary>
    Task<CompanyClaudeWorkspaceUsageResponse> GetUsageAsync(Guid companyId, CancellationToken cancellationToken = default);
}
