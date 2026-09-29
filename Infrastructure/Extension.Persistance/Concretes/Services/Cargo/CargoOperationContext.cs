using System;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// Bir kargo işleminin (oluşturma/iptal) HTTP log bağlamı için sabit bilgileri.
/// </summary>
public sealed record CargoOperationContext(
    Guid CompanyId,
    string ProviderCode,
    string ProviderName,
    string ToolName);
