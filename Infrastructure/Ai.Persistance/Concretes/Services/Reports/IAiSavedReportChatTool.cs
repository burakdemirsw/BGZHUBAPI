using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// AI Sohbet'in kayıtlı özel raporu adıyla açma aracı. Kullanıcı yalnız kendi raporlarını ve şirketinde paylaşılanları
/// açabilir; rapor, Özel Raporlar ekranındaki gibi kaynakları yeniden okunarak hesaplanır.
/// </summary>
public interface IAiSavedReportChatTool
{
    /// <summary>Aracın tanımı, kullanıcının raporlarının adlarıyla; açabileceği rapor yoksa null.</summary>
    Task<OpenAiTool?> GetToolAsync(Guid companyId, Guid? userId, CancellationToken cancellationToken = default);

    bool IsSavedReportTool(string toolName);

    /// <summary>Adı verilen raporu çalıştırır. Bulunamayan ya da birden çok rapora uyan ad modele seçeneklerle döner.</summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(Guid companyId, Guid? userId, string argumentsJson, CancellationToken cancellationToken = default);
}
