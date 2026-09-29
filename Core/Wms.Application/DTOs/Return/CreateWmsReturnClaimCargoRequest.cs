using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi için kargo gönderisi açma isteği. Şirket, sipariş ve talep rotadan gelir; paketin
/// teslim edileceği adres şirketin deposundan çözülür, istekle gelmez.
/// <paramref name="CargoExtensionId"/> boşsa talepte seçilen kargo firması kullanılır;
/// paket ölçüleri boşsa tek koli / 1 desi / 1 kg varsayılır.
/// </summary>
public sealed record CreateWmsReturnClaimCargoRequest(
    Guid? CargoExtensionId = null,
    int? PieceCount = null,
    int? Desi = null,
    int? Kg = null);
