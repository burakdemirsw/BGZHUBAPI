#nullable enable

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.CompanyReport;

namespace Application.Services;

/// <summary>Şirket Raporları: uygulamaların bütün şirketlerdeki kullanımı. Yetkiyi (Sistem Yöneticisi) controller denetler.</summary>
public interface ICompanyReportService
{
    /// <summary>Bütün uygulamaların şirket şirket sayıları, önceki dönemle birlikte.</summary>
    Task<CompanyReportResponse> GetAsync(CompanyReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>Ayrıntılı raporlarda seçilebilen şirketler: lisansı ya da herhangi bir uygulamada hareketi olanlar, ada göre.</summary>
    Task<IReadOnlyList<CompanyReportCompanyOption>> GetCompaniesAsync(CancellationToken cancellationToken = default);
}
