using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.User;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Kullanıcılar. Personel yalnız kendi şirketinin kullanıcılarını görür ve yönetir; Sistem Yöneticisi her şirketinkini
/// (<see cref="ICompanyAccessService"/>). Şirket istekte gelse bile token'daki kullanıcıya göre doğrulanır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;
    private readonly ICompanyAccessService _companyAccess;

    public UsersController(IUserService userService, IAuthService authService, ICompanyAccessService companyAccess)
    {
        _userService = userService;
        _authService = authService;
        _companyAccess = companyAccess;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw AppErrors.InvalidCredentials;

    /// <summary>
    /// Kullanıcıları sayfalı getirir. Personel için her zaman kendi şirketi; Sistem Yöneticisi istediği şirketi
    /// (<c>companyId</c> boşsa bütün kullanıcıları) görür.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PaginatedResponse<UserResponse>>>> GetAllAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        Guid? requestedCompanyId = request.CompanyId == Guid.Empty ? null : request.CompanyId;
        var companyId = await _companyAccess.ResolveCompanyScopeAsync(CurrentUserId, requestedCompanyId, cancellationToken);

        var (items, totalCount) = await _userService.GetAllAsync(request.PageNumber, request.PageSize, companyId);
        var data = PaginatedResponse<UserResponse>.Create(items, totalCount, request.PageNumber, request.PageSize);
        return Ok(ApiResponse<PaginatedResponse<UserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre kullanıcı getirir (kendi şirketindeki ya da Sistem Yöneticisi).
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessUserAsync(CurrentUserId, id, cancellationToken);
        var data = await _userService.GetByIdAsync(id);
        return Ok(ApiResponse<UserResponse>.Success(data));
    }

    /// <summary>
    /// İsteği yapan personelin şirketine yeni kullanıcı ekler. Şirket istekte taşınmaz, token'daki kullanıcının
    /// kaydından okunur. <c>Auth/register</c> her kayıtta yeni şirket açtığı için şirkete kullanıcı eklemede kullanılmaz.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserResponse>>> CreateAsync([FromBody] CreateUserRequest request)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
            return Unauthorized(ApiResponse<UserResponse>.Fail("Oturum bilgisi okunamadı.", 401));

        var user = await _authService.CreateCompanyUserAsync(request, currentUserId);
        var data = await _userService.GetByIdAsync(user.Id);
        var response = ApiResponse<UserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Sistem Yöneticisi seçtiği şirkete kullanıcı ekler (Şirketler → şirket detayı → Kullanıcılar).
    /// </summary>
    [HttpPost("admin-create")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<UserResponse>>> AdminCreateAsync([FromBody] AdminCreateUserRequest request)
    {
        var user = await _authService.CreateUserForCompanyAsync(request);
        var data = await _userService.GetByIdAsync(user.Id);
        var response = ApiResponse<UserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut kullanıcıyı günceller (kendi şirketindeki ya da Sistem Yöneticisi).
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserRequest request, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessUserAsync(CurrentUserId, id, cancellationToken);
        await _userService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla güncellendi."));
    }

    /// <summary>
    /// Sistem Yöneticisi kullanıcıya yeni şifre verir (mevcut şifre sorulmaz). Şifre kullanıcıya e-postayla gitmez.
    /// </summary>
    [HttpPost("{id:guid}/reset-password")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> ResetPasswordAsync(Guid id, [FromBody] AdminResetPasswordRequest request)
    {
        await _authService.ResetUserPasswordAsync(id, request.NewPassword, CurrentUserId);
        return Ok(ApiResponse<object>.NoContent("Kullanıcının şifresi değiştirildi."));
    }

    /// <summary>
    /// Kullanıcıyı siler: personel kendi şirketindekini, Sistem Yöneticisi her şirketinkini. Kişi kendini silemez;
    /// kullanıcıya bağlı geçmiş kayıt varsa silinmez (pasife alınması önerilir).
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
            return Unauthorized(ApiResponse<object>.Fail("Oturum bilgisi okunamadı.", 401));

        await _userService.DeleteCompanyUserAsync(id, currentUserId);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla silindi."));
    }

    /// <summary>
    /// Kullanıcıya e-posta onay maili gönderir.
    /// </summary>
    [HttpPost("send-confirm-mail/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> SendConfirmMailToUserAsync(Guid id, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessUserAsync(CurrentUserId, id, cancellationToken);
        await _userService.SendConfirmMailToUserAsync(id);
        return Ok(ApiResponse<object>.Success("E-posta onay maili başarıyla gönderildi."));
    }

    /// <summary>
    /// Kullanıcının e-postasını token ile onaylar.
    /// </summary>
    [HttpPost("confirm-mail/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> ConfirmUserMailAsync(Guid id, [FromQuery] string token)
    {
        await _userService.ConfirmUserMailAsync(id, token);
        return Ok(ApiResponse<object>.NoContent("E-posta başarıyla onaylandı."));
    }
}
