using Application.DTOs.BackgroundJobs;
using Application.DTOs.RoleUser;
using Application.Services;
using Application.Services.BackgroundJobs;
using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Zamanlanmış arka plan işlerinin yönetimi: açma/kapama, aralık/paralellik (dbo.BackgroundJobs), işe özel parametre
/// tanımları (dbo.BackgroundJobSettingDefinitions) ve değerleri (dbo.BackgroundJobSettings), hemen çalıştırma ve son çalışmanın sonucu.
/// İşler tüm şirketleri etkilediği için değiştiren uçlar yalnız Sistem Yöneticisi'ne açıktır (<see cref="SystemAdminRequiredAttribute"/>);
/// okuma uçları menüsü olan her oturumlu kullanıcıya açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/background-jobs")]
public class BackgroundJobsController : ControllerBase
{
    private readonly IBackgroundJobService _backgroundJobService;
    private readonly IRoleUserService _roleUserService;

    public BackgroundJobsController(IBackgroundJobService backgroundJobService, IRoleUserService roleUserService)
    {
        _backgroundJobService = backgroundJobService;
        _roleUserService = roleUserService;
    }

    /// <summary>
    /// Oturumdaki kullanıcının işleri değiştirip değiştiremeyeceğini döner; ekran düzenleme düğmelerini buna göre gösterir.
    /// </summary>
    [HttpGet("access")]
    public async Task<ActionResult<ApiResponse<BackgroundJobAccessResponse>>> GetAccessAsync(CancellationToken cancellationToken)
    {
        bool canManage = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
        return Ok(ApiResponse<BackgroundJobAccessResponse>.Success(new BackgroundJobAccessResponse(canManage)));
    }

    /// <summary>
    /// Tüm işleri durumları ve ayarlarıyla listeler.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<BackgroundJobResponse>>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var data = await _backgroundJobService.GetAllAsync(cancellationToken);
        return Ok(ApiResponse<List<BackgroundJobResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İşi koduyla (ör. MARKETPLACE_QUESTION_SYNC) getirir.
    /// </summary>
    [HttpGet("{code}")]
    public async Task<ActionResult<ApiResponse<BackgroundJobResponse>>> GetByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var data = await _backgroundJobService.GetByCodeAsync(code, cancellationToken);
        return Ok(ApiResponse<BackgroundJobResponse>.Success(data));
    }

    /// <summary>
    /// İşi açar/kapatır, aralığını, paralelliğini veya kilit süresini değiştirir; değişiklik sonraki turda yansır.
    /// </summary>
    [SystemAdminRequired]
    [HttpPut("{code}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(string code, [FromBody] UpdateBackgroundJobRequest request, CancellationToken cancellationToken)
    {
        await _backgroundJobService.UpdateAsync(code, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Arka plan işi güncellendi."));
    }

    /// <summary>
    /// Parametrenin değerini yazar; tanımdaki tipe ve alt/üst sınıra göre doğrulanır. Boş değer varsayılana döner.
    /// </summary>
    [SystemAdminRequired]
    [HttpPut("{code}/settings/{settingKey}")]
    public async Task<ActionResult<ApiResponse<object>>> UpsertSettingAsync(string code, string settingKey, [FromBody] UpsertBackgroundJobSettingRequest request, CancellationToken cancellationToken)
    {
        await _backgroundJobService.UpsertSettingAsync(code, settingKey, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Parametre değeri kaydedildi."));
    }

    /// <summary>
    /// Parametrenin değerini siler; tanımın varsayılanı geçerli olur.
    /// </summary>
    [SystemAdminRequired]
    [HttpDelete("{code}/settings/{settingKey}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteSettingAsync(string code, string settingKey, CancellationToken cancellationToken)
    {
        await _backgroundJobService.DeleteSettingAsync(code, settingKey, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Parametre değeri silindi."));
    }

    /// <summary>
    /// İşin parametre tanımlarını değerleriyle birlikte sırasına göre listeler.
    /// </summary>
    [HttpGet("{code}/setting-definitions")]
    public async Task<ActionResult<ApiResponse<List<BackgroundJobSettingResponse>>>> GetSettingDefinitionsAsync(string code, CancellationToken cancellationToken)
    {
        var data = await _backgroundJobService.GetSettingDefinitionsAsync(code, cancellationToken);
        return Ok(ApiResponse<List<BackgroundJobSettingResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İşin tek parametre tanımını değeriyle birlikte getirir.
    /// </summary>
    [HttpGet("{code}/setting-definitions/{settingKey}")]
    public async Task<ActionResult<ApiResponse<BackgroundJobSettingResponse>>> GetSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken)
    {
        var data = await _backgroundJobService.GetSettingDefinitionAsync(code, settingKey, cancellationToken);
        return Ok(ApiResponse<BackgroundJobSettingResponse>.Success(data));
    }

    /// <summary>
    /// İşe yeni parametre tanımı ekler. Anahtar işin options property adı olmalıdır; karşılığı olmayan anahtar çalışma anında yok sayılır.
    /// </summary>
    [SystemAdminRequired]
    [HttpPost("{code}/setting-definitions")]
    public async Task<ActionResult<ApiResponse<BackgroundJobSettingResponse>>> CreateSettingDefinitionAsync(string code, [FromBody] CreateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        var data = await _backgroundJobService.CreateSettingDefinitionAsync(code, request, cancellationToken);
        return CreatedAtAction("GetSettingDefinition", new { code, settingKey = data.Key }, ApiResponse<BackgroundJobSettingResponse>.Created(data));
    }

    /// <summary>
    /// Parametre tanımını günceller (görünen ad, açıklama, varsayılan, alt/üst sınır, zorunluluk, sıra, aktiflik).
    /// Pasif parametre yok sayılır; appsettings değeri geçerli olur.
    /// </summary>
    [SystemAdminRequired]
    [HttpPut("{code}/setting-definitions/{settingKey}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateSettingDefinitionAsync(string code, string settingKey, [FromBody] UpdateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        await _backgroundJobService.UpdateSettingDefinitionAsync(code, settingKey, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Parametre tanımı güncellendi."));
    }

    /// <summary>
    /// Parametre tanımını değeri ve extension bağlarıyla birlikte siler. Kodda tanımlı parametre sonraki açılışta
    /// varsayılanlarıyla geri eklenir; kalıcı kapatmak için tanım pasife alınır.
    /// </summary>
    [SystemAdminRequired]
    [HttpDelete("{code}/setting-definitions/{settingKey}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken)
    {
        await _backgroundJobService.DeleteSettingDefinitionAsync(code, settingKey, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Parametre tanımı silindi."));
    }

    /// <summary>
    /// Açık işi hemen sıraya alır; en geç 15 saniye içinde çalışır.
    /// </summary>
    [SystemAdminRequired]
    [HttpPost("{code}/run-now")]
    public async Task<ActionResult<ApiResponse<object>>> RunNowAsync(string code, CancellationToken cancellationToken)
    {
        await _backgroundJobService.RunNowAsync(code, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("İş sıraya alındı."));
    }
}
