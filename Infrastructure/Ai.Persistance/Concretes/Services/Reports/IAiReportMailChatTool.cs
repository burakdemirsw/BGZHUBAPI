using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// AI Sohbet'in rapor gönderme aracı: "bu raporu yarın 9'da Ayşe'ye gönder", "her pazartesi muhasebeye yolla". Raporu hemen
/// gönderir ya da zamanlamasını kurar. Eklentinin değil sohbetin aracıdır (Araç İzinleri'nde yer almaz).
/// </summary>
public interface IAiReportMailChatTool
{
    /// <summary>Aracın tanımı; soruyu soran kullanıcı bilinmiyorsa null.</summary>
    OpenAiTool? GetTool(Guid? userId);

    bool IsReportMailTool(string toolName);

    /// <summary>
    /// Önce yapılacak işin özetini döner; aynı iş, kullanıcı sonraki mesajında onaylayınca yapılır (onay sunucuda denetlenir).
    /// Yapılamayan iş fırlatılmaz, nedeni modele sonuç olarak döner.
    /// </summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(AiReportMailChatContext context, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <param name="CompanyId">Konuşmanın şirketi.</param>
/// <param name="UserId">Soruyu soran kullanıcı.</param>
/// <param name="PreviousExecutions">Bu turda daha önce çalışan araçlar.</param>
public sealed record AiReportMailChatContext(
    Guid CompanyId,
    Guid? UserId,
    Guid ConversationId,
    IReadOnlyList<NebimToolExecutionResponse> PreviousExecutions);
