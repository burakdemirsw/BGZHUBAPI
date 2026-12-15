#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="CompanyId">Sohbetin şirketi.</param>
/// <param name="UserId">Soran kullanıcı; iş onun adına ve yetkisiyle yapılır.</param>
/// <param name="ConversationId">Sohbet; onay kaydı buradan okunur.</param>
/// <param name="PreviousExecutions">Bu turda daha önce çalışan araçlar (onay denetimi için).</param>
internal sealed record AppActionChatContext(
    Guid CompanyId, Guid? UserId, Guid ConversationId, IReadOnlyList<NebimToolExecutionResponse> PreviousExecutions);

/// <summary>
/// AI Sohbet'in uygulama işleri araçları: BGZHUB'daki uygulamaların (Akıllı Uyarılar, E-Ticaret SMS …) ayarlarını ve kayıtlarını
/// sohbetten okur ve değiştirir (<see cref="IAiAppActionGateway"/>). Eklentinin değil sohbetin aracıdır, Araç İzinleri'nde yer
/// almaz: iş kullanıcının ekrandaki yetkisiyle yapılır. Değişiklik onay kapısından geçer (<see cref="AiChatActionApproval"/>).
/// </summary>
internal interface IAppActionChatTool
{
    /// <summary>Kayıt değiştirmeyen araçlar (işleri listeleme, işin alanları, okuma).</summary>
    IReadOnlyList<OpenAiTool> GetReadTools();

    /// <summary>Değişiklik aracı; onaydan önce yalnız özet döner.</summary>
    OpenAiTool GetChangeTool();

    bool IsAppActionTool(string toolName);

    /// <summary>Kendisi özet gösterip kullanıcının sonraki mesajdaki onayını arayan araç.</summary>
    bool RequiresApproval(string toolName);

    /// <summary>Yapılamayan iş fırlatılmaz, nedeni modele sonuç olarak döner.</summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(
        AppActionChatContext context, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}
