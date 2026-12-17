using System.Collections.Generic;
using System.Text.Json;

namespace Extension.Application.DTOs.Nebim;

/// <summary>
/// Nebim RunProc sorgu parametresi. Name, sorgudaki parametre adıyla birebir aynı olmalıdır.
/// </summary>
public sealed record NebimProcParameter(string Name, string Value);

/// <summary>
/// Nebim'de çalıştırılacak sorgu (Integrator RunProc istek modeliyle aynıdır).
/// </summary>
public sealed record NebimRunProcRequest(string ProcName, IReadOnlyList<NebimProcParameter> Parameters);

/// <summary>
/// Nebim IntegratorService/post istek modeli. Content, Nebim'e olduğu gibi gönderilen JSON modelidir.
/// </summary>
public sealed record NebimPostRequest(string OperationName, JsonElement Content);
