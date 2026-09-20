using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Ai.Application.Services;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Veritabanındaki Nebim query kayıtlarından tool üretir ve çalıştırır.
/// </summary>
public interface INebimToolRouter
{
    /// <summary>
    /// Şirketin tüm aktif Nebim tool'larını döner; mesaja göre ön eleme yapılmaz.
    /// </summary>
    Task<NebimToolSelectionResponse> SelectToolsAsync(Guid companyId, CancellationToken cancellationToken = default);

    Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task<List<OpenAiTool>> GetToolsByNamesAsync(Guid companyId, IEnumerable<string> toolNames, CancellationToken cancellationToken = default);
    Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, Guid? conversationId = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kullanıcı mesajına göre çözümlenen Nebim tool adaylarını ve eşleşme bilgisini taşır.
/// </summary>
public record NebimToolSelectionResponse(
    List<OpenAiTool> Tools,
    List<string> CandidateToolNames,
    List<string> MatchedCategoryNames,
    bool HasCategoryMatch,
    bool HasToolMatch);
