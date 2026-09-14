using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;

namespace Application.Services.Nebim;

/// <summary>
/// Nebim execution log kayıtlarından yerel planner eğitim datası üretir ve opsiyonel trainer çalıştırır.
/// </summary>
public interface INebimPlannerTrainingService
{
    /// <summary>
    /// Başarılı Nebim execution log kayıtlarını JSONL eğitim datasına dönüştürür.
    /// İstenirse konfigüre edilen yerel trainer komutunu da çalıştırır.
    /// </summary>
    Task<NebimPlannerTrainingResponse> TrainFromExecutionLogsAsync(
        NebimPlannerTrainingRequest request,
        CancellationToken cancellationToken = default);
}
