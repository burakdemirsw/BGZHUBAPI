using System.Security.Claims;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet'in <c>@</c> listesindeki BGZHUB satırı: kullanıcının sohbetten yönetebildiği uygulamalar ("Neler yapabilirim?"
/// paneli). İşler <see cref="AiActionAttribute"/> ile açılır; liste kullanıcının lisansına ve rolündeki ekranlara göredir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiChatAppActionsController(IAiAppActionGateway gateway) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Kullanıcının sohbetten iş yapabildiği uygulamalar, okuma ve değişiklik sayısıyla; hiç yoksa boş liste.</summary>
    [HttpGet("apps")]
    public async Task<ActionResult<ApiResponse<List<AiChatAppResponse>>>> GetAppsAsync(CancellationToken cancellationToken)
    {
        var actions = await gateway.GetActionsAsync(CurrentUserId, cancellationToken);
        var apps = actions
            .GroupBy(action => action.AppName)
            .Select(group => new AiChatAppResponse(
                group.Key,
                group.Count(action => action.Kind == AiAppActionKind.Read),
                group.Count(action => action.Kind == AiAppActionKind.Change)))
            .ToList();

        return Ok(ApiResponse<List<AiChatAppResponse>>.Success(apps));
    }
}

/// <param name="App">Uygulamanın ekrandaki adı.</param>
/// <param name="ReadCount">Sohbetten bakılabilen iş sayısı.</param>
/// <param name="ChangeCount">Sohbetten onayla yapılabilen değişiklik sayısı.</param>
public sealed record AiChatAppResponse(string App, int ReadCount, int ChangeCount);
