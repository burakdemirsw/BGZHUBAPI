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

    Task<List<OpenAiTool>> GetToolsByNamesAsync(Guid companyId, IEnumerable<string> toolNames, CancellationToken cancellationToken = default);
    Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <summary>
/// Şirkete sunulan Nebim araçları.
/// </summary>
public record NebimToolSelectionResponse(List<OpenAiTool> Tools)
{
    /// <summary>Sunulan araçların adları.</summary>
    public List<string> ToolNames => Tools.ConvertAll(tool => tool.Name);

    /// <summary>Şirkete sunulan en az bir araç var.</summary>
    public bool HasToolMatch => Tools.Count > 0;
}
