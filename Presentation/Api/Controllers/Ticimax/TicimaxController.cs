using Api.Common.Models;
using Application.DTOs.Integration;
using Application.DTOs.Ticimax;
using Application.Services;
using ExternalServices.Ticimax.Customer;
using ExternalServices.Ticimax.Order;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Ticimax;

/// <summary>
/// Ticimax entegrasyon işlemleri controller'ı.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TicimaxController : ControllerBase
{
    private readonly ITicimaxCustomerService _ticimaxCustomerService;
    private readonly ITicimaxOrderService _ticimaxOrderService;
    private readonly IIntegrationService _integrationService;
    private readonly IXmlFeedService _xmlFeedService;

    public TicimaxController(
        ITicimaxCustomerService ticimaxCustomerService,
        ITicimaxOrderService ticimaxOrderService,
        IIntegrationService integrationService,
        IXmlFeedService xmlFeedService)
    {
        _ticimaxCustomerService = ticimaxCustomerService;
        _ticimaxOrderService = ticimaxOrderService;
        _integrationService = integrationService;
        _xmlFeedService = xmlFeedService;
    }

    /// <summary>
    /// Son 'days' günlük Ticimax kargo firmalarını getirir.
    /// </summary>
    /// <param name="integrationUserId">Integration user ID</param>
    /// <param name="companyId">Company ID</param>
    /// <param name="days">Kaç günlük verinin çekileceği (varsayılan 15)</param>
    [HttpGet("cargo-firms/recent")]
    public async Task<ActionResult<ApiResponse<List<TicimaxShipmentDto>>>> GetCargoInfos([FromQuery] Guid integrationUserId, [FromQuery] Guid companyId, [FromQuery] int days = 15)
    {
        var result = await _ticimaxOrderService.GetCargoInfos(integrationUserId, companyId, days);

        if (!result.Success)
            return BadRequest(ApiResponse<List<TicimaxShipmentDto>>.Fail(result.Message, 400));

        return Ok(ApiResponse<List<TicimaxShipmentDto>>.Success(result.Shipments ?? new List<TicimaxShipmentDto>(), result.Shipments?.Count));
    }

    /// <summary>
    /// Ticimax entegrasyonunu bağlar.
    /// IntegrationUser ve IntegrationProperties (Xml_Url, Web_Servis_Kodu, Alan_Adı) oluşturur.
    /// </summary>
    /// <param name="request">Ticimax bağlantı isteği</param>
    /// <returns>Oluşturulan kayıtların ID'leri</returns>
    [HttpPost("connect-ticimax")]
    public async Task<ActionResult<ApiResponse<ConnectTicimaxResponse>>> ConnectTicimaxAsync([FromBody] ConnectTicimaxRequest request)
    {
        var result = await _integrationService.ConnectTicimaxAsync(request);

        var testOk = await _ticimaxOrderService.TestTicimaxAsync(result.IntegrationUserId, request.CompanyId);
        if (!testOk)
        {
            await _integrationService.DeleteIntegrationUserAsync(result.IntegrationUserId);
            return BadRequest(ApiResponse<ConnectTicimaxResponse>.Fail("Ticimax bağlantı testi başarısız. Oluşturulan kayıtlar silindi.", 400));
        }

        if (!string.IsNullOrWhiteSpace(request.XmlUrl))
        {
            await _xmlFeedService.SyncFeedAsync(
                request.XmlUrl,
                request.CompanyId,
                result.IntegrationUserId);
        }

        return Ok(ApiResponse<ConnectTicimaxResponse>.Created(result));
    }

    /// <summary>
    /// Müşteriyi Ticimax'a kaydeder.
    /// IntegrationProperties'den Web_Servis_Kodu ve Alan_Adı değerlerini alır.
    /// Customer ve CustomerAddress tablosundan müşteri bilgilerini alır.
    /// </summary>
    /// <param name="request">Ticimax müşteri kaydetme isteği</param>
    /// <returns>Ticimax müşteri ID ve adres ID</returns>
    [HttpPost("customers")]
    public async Task<ActionResult<ApiResponse<TicimaxSaveCustomerResult>>> SaveCustomerAsync([FromBody] SaveCustomerToTicimaxRequest request)
    {
        var result = await _ticimaxCustomerService.SaveCustomerToTicimaxAsync(
            request.IntegrationUserId,
            request.CompanyId,
            request.CustomerId);

        return Ok(ApiResponse<TicimaxSaveCustomerResult>.Success(result));
    }

    /// <summary>
    /// Siparişi Ticimax'a kaydeder.
    /// IntegrationProperties'den Web_Servis_Kodu ve Alan_Adı değerlerini alır.
    /// Order ve OrderItems tablosundan sipariş bilgilerini alır.
    /// Başarılı olursa Order tablosundaki IntegrationOrderNo ve IntegrationOrderId değerlerini günceller.
    /// </summary>
    /// <param name="request">Ticimax sipariş kaydetme isteği</param>
    /// <returns>Ticimax sipariş ID ve sipariş numarası</returns>
    [HttpPost("orders")]
    public async Task<ActionResult<ApiResponse<TicimaxSaveOrderResult>>> SaveOrderAsync([FromBody] SaveOrderToTicimaxControllerRequest request)
    {
        var result = await _ticimaxOrderService.SaveOrderToTicimaxAsync(
            request.IntegrationUserId,
            request.CompanyId,
            request.OrderId);

        if (!result.Success)
            return BadRequest(ApiResponse<TicimaxSaveOrderResult>.Fail(result.Message, 400));

        return Ok(ApiResponse<TicimaxSaveOrderResult>.Success(result));
    }

    /// <summary>
    /// Test endpoint: Ticimax bağlantısını ve veri çekimini kontrol eder (son 1 günlük sipariş sorgusu).
    /// </summary>
    [HttpGet("test-connection")]
    public async Task<ActionResult<ApiResponse<bool>>> TestTicimaxAsync([FromQuery] Guid integrationUserId, [FromQuery] Guid companyId)
    {
        var ok = await _ticimaxOrderService.TestTicimaxAsync(integrationUserId, companyId);

        if (!ok)
            return BadRequest(ApiResponse<bool>.Fail("Ticimax bağlantı testi başarısız.", 400));

        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>
    /// Ticimax bağlantı ayarlarını günceller (XmlUrl, WebServisKodu, Site, kargoId) — Integration tarafındaki UpdateTicimaxAsync çağrılır.
    /// </summary>
    [HttpPost("update-ticimax")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTicimaxAsync([FromBody] UpdateTicimaxRequest request)
    {
        try
        {
            await _integrationService.UpdateTicimaxAsync(request);

            var testOk = await _ticimaxOrderService.TestTicimaxAsync(request.IntegrationUserId, request.CompanyId);
            if (!testOk)
            {
                await _integrationService.DeleteIntegrationUserAsync(request.IntegrationUserId);
                return BadRequest(ApiResponse<object>.Fail("Ticimax bağlantı testi başarısız. Entegrasyon silindi.", 400));
            }

            return Ok(ApiResponse<object>.NoContent("Ticimax bağlantı bilgileri başarıyla güncellendi."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, 400));
        }
    }
}
