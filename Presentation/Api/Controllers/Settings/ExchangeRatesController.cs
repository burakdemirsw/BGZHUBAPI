using Api.Common;
using Api.Common.Models;
using Application.DTOs.ExchangeRate;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Döviz kurları (dbo.ExchangeRates): client'taki Döviz Kurları sayfası (/admin/exchange-rates) okur. Kurları
/// EXCHANGE_RATE_SYNC arka plan işi TCMB'den çeker; elle çekme ve servis ayarları BackgroundJobsController'dadır
/// (run-now, parametreler). Yalnız Sistem Yöneticisi'ne açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/exchange-rates")]
public class ExchangeRatesController : ControllerBase
{
    private readonly IExchangeRateService _exchangeRateService;

    public ExchangeRatesController(IExchangeRateService exchangeRateService)
    {
        _exchangeRateService = exchangeRateService;
    }

    /// <summary>
    /// Kurları yeni bülten başta listeler. Süzgeç: currencyCode (boşsa hepsi), startDate / endDate (yyyy-MM-dd,
    /// bülten tarihi; boşsa son 30 gün, en fazla 366 gün).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<ExchangeRateResponse>>>> GetListAsync([FromQuery] ExchangeRateListRequest request, CancellationToken cancellationToken)
    {
        var data = await _exchangeRateService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<List<ExchangeRateResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Kuru kaydedilmiş dövizler (ekrandaki döviz seçimi).
    /// </summary>
    [HttpGet("currencies")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetCurrenciesAsync(CancellationToken cancellationToken)
    {
        var data = await _exchangeRateService.GetCurrenciesAsync(cancellationToken);
        return Ok(ApiResponse<List<string>>.Success(data, data.Count));
    }
}
