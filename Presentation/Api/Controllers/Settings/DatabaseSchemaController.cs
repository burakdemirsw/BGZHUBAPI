using Api.Common;
using Api.Common.Models;
using Application.DTOs.DatabaseSchema;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Veritabanı şeması (tablo, kolon, ilişki tanımları). Yalnız okur ve yalnız Sistem Yöneticisi'ne açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class DatabaseSchemaController : ControllerBase
{
    private readonly IDatabaseSchemaService _databaseSchemaService;

    public DatabaseSchemaController(IDatabaseSchemaService databaseSchemaService)
    {
        _databaseSchemaService = databaseSchemaService;
    }

    /// <summary>
    /// Bütün tabloları uygulamalara göre gruplanmış hâlde, kolonları ve ilişkileriyle döner.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<DatabaseSchemaResponse>>> GetAsync(CancellationToken cancellationToken)
    {
        var data = await _databaseSchemaService.GetAsync(cancellationToken);
        return Ok(ApiResponse<DatabaseSchemaResponse>.Success(data, data.Tables.Count));
    }
}
