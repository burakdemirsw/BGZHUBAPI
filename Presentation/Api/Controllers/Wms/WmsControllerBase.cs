using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wms.Domain.Exceptions;

namespace Api.Controllers.Wms;

/// <summary>
/// WMS controller'larının ortak tabanı. Tek işi oturumdaki kullanıcının Id'sini JWT'den
/// çözmektir; WMS servisleri audit alanlarını (CreatedUserId / LastUpdatedUserId) bu değerle yazar.
/// Claim okuma HTTP concern'ü olduğu için servis katmanına taşınmaz.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
public abstract class WmsControllerBase : ControllerBase
{
    /// <summary>Oturumdaki kullanıcının Id'si; token'da yoksa null.</summary>
    protected Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>
    /// Kayıt yazan uçların kullandığı kullanıcı. WMS audit kolonları zorunlu olduğu için
    /// token'da kullanıcı yoksa istek reddedilir.
    /// </summary>
    protected Guid RequiredUserId => CurrentUserId ?? throw WmsErrors.UserContextMissing;
}
