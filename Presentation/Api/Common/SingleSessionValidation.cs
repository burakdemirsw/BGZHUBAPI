using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.Auth;
using Application.Helpers;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Api.Common;

/// <summary>
/// Token'ın oturumu hâlâ geçerli mi (<see cref="IUserSessionService"/>): hesaba başka cihazdan girildiyse (<c>AUTH_017</c>) ya
/// da şifre değiştiyse (<c>AUTH_018</c>) oturum isteyen uçlar 401 döner. Canlı bağlantılar (<c>/hubs</c>) da aynı denetimden
/// geçer.
/// </summary>
public static class SingleSessionValidation
{
    /// <summary>İmzası ve süresi geçerli token için çalışır.</summary>
    // Hata fırlatılmaz: girişe açık uçlar (ör. login) eski token'la gelen istekte de çalışmaya devam eder
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return;

        Guid? sessionId = Guid.TryParse(context.Principal.FindFirstValue(TokenClaimNames.SessionId), out var id) ? id : null;

        var sessions = context.HttpContext.RequestServices.GetRequiredService<IUserSessionService>();
        switch (await sessions.GetStateAsync(userId, sessionId))
        {
            case UserSessionState.Replaced:
                context.Fail(AppErrors.SessionReplaced);
                break;
            case UserSessionState.Closed:
                context.Fail(AppErrors.SessionClosedByPasswordChange);
                break;
        }
    }

    /// <summary>401 yanıtına nedenini yazar; client giriş ekranında onu gösterir. Diğer 401'ler gövdesiz kalır.</summary>
    public static async Task WriteReasonAsync(JwtBearerChallengeContext context)
    {
        if (context.AuthenticateFailure is not AppException error)
            return;

        context.HandleResponse();
        context.Response.StatusCode = error.StatusCode;
        await context.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail(error.Message, error.StatusCode, context.HttpContext.TraceIdentifier, error.ErrorCode));
    }
}
