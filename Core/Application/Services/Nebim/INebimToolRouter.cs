using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Services;

namespace Application.Services.Nebim;

/// <summary>
/// Veritabanındaki Nebim query kayıtlarından tool üretir ve çalıştırır.
/// </summary>
public interface INebimToolRouter
{
    /// <summary>
    /// Kullanıcı isteğine göre uygun Nebim tool adaylarını çözümler.
    /// </summary>
    Task<NebimToolSelectionResponse> SelectToolsAsync(Guid companyId, string? userRequest, CancellationToken cancellationToken = default);

    Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, string? userRequest = null, CancellationToken cancellationToken = default);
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
