using Api.Common;
using Api.Common.Models;
using Application.DTOs.CompanyReport;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Şirket Raporları ekranı: uygulamaların bütün şirketlerdeki kullanımı. Yalnız Sistem Yöneticisi.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class CompanyReportsController : ControllerBase
{
    private readonly ICompanyReportService _companyReportService;

    public CompanyReportsController(ICompanyReportService companyReportService)
    {
        _companyReportService = companyReportService;
    }

    /// <summary>Bütün uygulamaların şirket şirket sayıları, aynı uzunluktaki önceki dönemle birlikte.</summary>
    [HttpPost("summary")]
    public async Task<ActionResult<ApiResponse<CompanyReportResponse>>> GetSummaryAsync(
        [FromBody] CompanyReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _companyReportService.GetAsync(request, cancellationToken);
        return Ok(ApiResponse<CompanyReportResponse>.Success(data));
    }

    /// <summary>Uygulamaların ayrıntılı raporlarında seçilebilen şirketler, ada göre.</summary>
    [HttpGet("companies")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CompanyReportCompanyOption>>>> GetCompaniesAsync(CancellationToken cancellationToken)
    {
        var data = await _companyReportService.GetCompaniesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<CompanyReportCompanyOption>>.Success(data, data.Count));
    }
}
