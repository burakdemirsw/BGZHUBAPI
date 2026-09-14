using System;

namespace Application.DTOs.Nebim;

/// <summary>
/// Nebim query execution log kayıtlarından yerel planner eğitim datası üretme isteği.
/// </summary>
public sealed record NebimPlannerTrainingRequest(
    Guid CompanyId,
    int? Take,
    bool? ExecuteTrainer);

/// <summary>
/// Yerel planner eğitim datası üretim sonucu.
/// </summary>
public sealed record NebimPlannerTrainingResponse(
    bool Success,
    int ExportedSampleCount,
    int SkippedSampleCount,
    string DatasetPath,
    bool TrainerExecuted,
    int? TrainerExitCode,
    string? TrainerOutput,
    string Message);
