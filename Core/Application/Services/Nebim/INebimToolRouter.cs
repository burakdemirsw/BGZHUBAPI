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
    Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, Guid? conversationId = null, CancellationToken cancellationToken = default);
}
