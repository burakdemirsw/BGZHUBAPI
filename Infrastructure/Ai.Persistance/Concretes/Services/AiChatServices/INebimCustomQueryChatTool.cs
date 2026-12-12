using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// AI Sohbet'in özel sorgu araçları: sorguyu kullanıcı isteyince kaydeder ve güncellenecek sorgunun metnini modele verir.
/// Sorguyu çalıştıran araçlar Nebim'indir (<see cref="INebimToolRouter"/>).
/// </summary>
public interface INebimCustomQueryChatTool
{
    /// <summary>Araçların tanımı; AI bu turda kendi sorgusunu yazamıyorsa boş.</summary>
    IReadOnlyList<OpenAiTool> GetTools(NebimToolSelectionResponse toolSelection);

    bool IsCustomQueryChatTool(string toolName);

    /// <summary>Aracı çalıştırır; yapılamayan işlem fırlatılmaz, nedeni modele sonuç olarak döner.</summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(NebimCustomQueryChatContext context, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <param name="UserId">Soruyu soran kullanıcı.</param>
/// <param name="PreviousExecutions">Bu turda daha önce çalışan araçlar.</param>
public sealed record NebimCustomQueryChatContext(
    Guid CompanyId,
    Guid? UserId,
    Guid ConversationId,
    IReadOnlyList<NebimToolExecutionResponse> PreviousExecutions);
