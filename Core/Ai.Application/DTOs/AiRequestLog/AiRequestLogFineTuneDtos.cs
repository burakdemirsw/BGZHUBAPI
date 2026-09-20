using System;

namespace Ai.Application.DTOs.AiRequestLog;

/// <summary>
/// AiRequestLogs kayıtlarından Qwen fine-tune dataseti hazırlama isteği.
/// </summary>
public sealed record AiRequestLogFineTunePrepareRequest(
    Guid CompanyId,
    int? Take,
    bool? ExecuteTrainer);

/// <summary>
/// Qwen fine-tune dataset hazırlama sonucu.
/// </summary>
public sealed record AiRequestLogFineTunePrepareResponse(
    bool Success,
    int ExportedSampleCount,
    int SkippedSampleCount,
    string DatasetPath,
    bool TrainerExecuted,
    int? TrainerExitCode,
    string? TrainerOutput,
    string Message);
