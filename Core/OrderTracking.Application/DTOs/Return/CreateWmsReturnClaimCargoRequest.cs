using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi için kargo gönderisi açma isteği. Şirket, sağlayıcı, sipariş ve talep istekte taşınır; paketin
/// teslim edileceği adres şirketin deposundan çözülür, istekle gelmez.
/// <paramref name="CargoExtensionId"/> boşsa talepte seçilen kargo firması kullanılır;
/// paket ölçüleri boşsa tek koli / 1 desi / 1 kg varsayılır.
/// </summary>
public sealed record CreateWmsReturnClaimCargoRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    string ClaimNumber,
    Guid? CargoExtensionId = null,
    int? PieceCount = null,
    int? Desi = null,
    int? Kg = null);
