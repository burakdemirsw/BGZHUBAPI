using Api.Common.Models;
using Application.DTOs.Integration;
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
    /// Ticimax entegrasyonunu bağlar.
    /// IntegrationUser, IntegrationConnection (XML_URL) ve IntegrationProperties (Web_Servis_Kodu, Alan_Adı) oluşturur.
    /// </summary>
    /// <param name="request">Ticimax bağlantı isteği</param>
    /// <returns>Oluşturulan kayıtların ID'leri</returns>
    [HttpPost("connect-ticimax")]
    public async Task<ActionResult<ApiResponse<ConnectTicimaxResponse>>> ConnectTicimaxAsync([FromBody] ConnectTicimaxRequest request)
    {
        var result = await _integrationService.ConnectTicimaxAsync(request);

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
}

/// <summary>
/// Ticimax müşteri kaydetme isteği.
/// </summary>
public record SaveCustomerToTicimaxRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    Guid CustomerId);

/// <summary>
/// Ticimax sipariş kaydetme isteği.
/// </summary>
public record SaveOrderToTicimaxControllerRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    Guid OrderId);
