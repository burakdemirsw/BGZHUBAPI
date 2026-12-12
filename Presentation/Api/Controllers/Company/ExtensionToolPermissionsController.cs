using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Company;
using Extension.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    /// <summary>
    /// AI Sohbet Araç İzinleri: eklentilerin AI araçları (okuma / yazma) ve hangilerinin sohbette kullanılabildiği.
    /// Şirket kendi iznini yönetir (şirket token'daki kullanıcının şirketidir); aracı bütün şirketler için açıp kapatmak
    /// ve varsayılanı değiştirmek yalnız Sistem Yöneticisi'ne açıktır.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [ApiController]
    [Route("api/[controller]")]
    public class ExtensionToolPermissionsController : ControllerBase
    {
        private readonly IExtensionToolPermissionService _permissionService;

        public ExtensionToolPermissionsController(IExtensionToolPermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        private Guid CurrentUserId =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

        /// <summary>Eklentilere göre araçlar ve kullanıcının şirketindeki izinleri.</summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<ExtensionToolPermissionsResponse>>> GetAsync(CancellationToken cancellationToken)
        {
            var data = await _permissionService.GetAsync(CurrentUserId, cancellationToken);
            return Ok(ApiResponse<ExtensionToolPermissionsResponse>.Success(data));
        }

        /// <summary>Kullanıcının şirketinde aracı açar / kapatır.</summary>
        [HttpPost("set")]
        public async Task<ActionResult<ApiResponse<ExtensionToolPermissionResponse>>> SetAsync([FromBody] SetExtensionToolPermissionRequest request, CancellationToken cancellationToken)
        {
            var data = await _permissionService.SetCompanyPermissionAsync(CurrentUserId, request, cancellationToken);
            return Ok(ApiResponse<ExtensionToolPermissionResponse>.Success(data));
        }

        /// <summary>Aracı bütün şirketler için açar / kapatır ve seçim yapmamış şirketlerdeki varsayılanı yazar.</summary>
        [SystemAdminRequired]
        [HttpPost("global")]
        public async Task<ActionResult<ApiResponse<ExtensionToolPermissionResponse>>> SetGlobalAsync([FromBody] SetExtensionToolGlobalRequest request, CancellationToken cancellationToken)
        {
            var data = await _permissionService.SetGlobalAsync(CurrentUserId, request, cancellationToken);
            return Ok(ApiResponse<ExtensionToolPermissionResponse>.Success(data));
        }
    }
}
