using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// DHL Kargo gönderi oluşturma, iptal ve takip operasyonları.
/// </summary>
public interface IDhlCargoService
{
    /// <summary>
    /// DHL Kargo gönderi durumunu gönderi (takip) numarası ya da referans numarasıyla çeker.
    /// </summary>
    Task<DhlPackageStatusResponse> GetPackageStatusAsync(Guid companyId, DhlPackageStatusQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gönderinin hareketlerini (şube, statü, teslim bilgisi) firmaya giden referans numarasıyla
    /// getirir (standardqueryapi/trackshipment). Hareketler sipariş faturalaştıktan sonra oluşur;
    /// gönderiye dönüşmemiş ya da DHL'de bulunmayan referansta boş liste döner.
    /// </summary>
    Task<List<CargoShipmentMovement>> GetShipmentMovementsAsync(Guid companyId, string referenceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitenin siparişe yazdığı takip numarasıyla gönderi hareketleri (eskiden yeniye). Numara gönderi numarası ya da referans
    /// olabilir, ikisi de denenir; hareket yoksa son durum tek hareket olarak döner, gönderi bulunamazsa boş liste.
    /// </summary>
    Task<List<CargoShipmentMovement>> FindShipmentMovementsAsync(Guid companyId, string trackingNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ortak kargo isteğinden gönderi oluşturur; açılan gönderi CargoShipments'a yazılır.
    /// Firma reddederse AppErrors.CargoCreateFailed fırlatır.
    /// </summary>
    Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade gönderisi oluşturur (standardcmdapi/createReturnOrder): paketi müşteri verir, gönderi
    /// şirketin hesabına açılır ve müşteriye gösterilecek iade etiketi adresi döner.
    /// Açılan gönderi CargoShipments'a iade (IsReturn) olarak yazılır.
    /// </summary>
    Task<CreateReturnCargoResponse> CreateReturnCargoAsync(Guid companyId, CreateReturnCargoRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gönderiyi ReferenceId ile iptal eder; açılan gönderi CargoShipments'a yazılır.
    /// Firma reddederse AppErrors.CargoCancelFailed fırlatır.
    /// </summary>
    Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default);
}
