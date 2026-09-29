using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi açıldığında müşteriye gösterilen özet: takip kodu, paketi hangi kargoya,
/// hangi müşteri numarasıyla, hangi tarihe kadar vereceği.
///
/// Kargo gönderisi talebi kesmez: firma gönderiyi açamazsa talep yine oluşur,
/// <paramref name="IsCargoCreated"/> false döner ve sebebi <paramref name="CargoErrorMessage"/>'dadır.
/// Bu durumda müşteri paketi firmanın anlaşmalı gönderi numarasıyla
/// (<paramref name="CargoCustomerNo"/>) şubeye teslim eder.
/// </summary>
public sealed record WmsReturnClaimResultResponse(
    string ReturnCode,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    DateTime ValidUntil,
    bool IsCargoCreated,
    WmsReturnClaimCargoResultResponse? Cargo,
    string? CargoErrorMessage);
