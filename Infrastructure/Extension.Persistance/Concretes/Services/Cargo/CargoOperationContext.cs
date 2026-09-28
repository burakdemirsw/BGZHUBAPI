using System;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// Bir kargo işleminin (oluşturma/iptal) log ve HTTP log bağlamı için sabit bilgileri.
/// </summary>
public sealed record CargoOperationContext(
    Guid CompanyId,
    string ProviderCode,
    string ProviderName,
    string ToolName,
    string OperationCode,
    string? OrderNumber,
    string? ReferenceId);
