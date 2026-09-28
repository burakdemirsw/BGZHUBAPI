using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi açıldığında müşteriye gösterilen özet: takip kodu ve paketi hangi kargoya,
/// hangi müşteri numarasıyla, hangi tarihe kadar vereceği.
/// </summary>
public sealed record WmsReturnClaimResultResponse(
    string ReturnCode,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    DateTime ValidUntil);
