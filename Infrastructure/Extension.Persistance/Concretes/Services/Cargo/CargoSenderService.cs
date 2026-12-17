using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// Gönderiyi <c>ExtensionDefinitions.Code</c>'a göre ilgili kargo servisine devreder.
/// Doğrulama, loglama ve hata sarmalama her firmanın kendi servisinde (<see cref="BaseCargoService"/>) yapılır;
/// burada yalnızca yönlendirme vardır.
/// </summary>
public class CargoSenderService : ICargoSenderService
{
    private readonly IDhlCargoService _dhlCargoService;
    private readonly IArasCargoService _arasCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly ISuratCargoService _suratCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;

    public CargoSenderService(
        IDhlCargoService dhlCargoService,
        IArasCargoService arasCargoService,
        IYurticiCargoService yurticiCargoService,
        ISuratCargoService suratCargoService,
        IHepsijetCargoService hepsijetCargoService)
    {
        _dhlCargoService = dhlCargoService;
        _arasCargoService = arasCargoService;
        _yurticiCargoService = yurticiCargoService;
        _suratCargoService = suratCargoService;
        _hepsijetCargoService = hepsijetCargoService;
    }

    /// <summary>Sağlayıcı kodu için kargo servisi tanımlı mı.</summary>
    public bool IsSupported(string? providerCode) => CargoProviderCodes.Resolve(providerCode) is not null;

    /// <summary>Gönderiyi ilgili firmada açar.</summary>
    public Task<CreateCargoResponse> CreateCargoAsync(
        Guid companyId,
        string providerCode,
        CreateCargoRequest request,
        CancellationToken cancellationToken = default)
        => CargoProviderCodes.Resolve(providerCode) switch
        {
            CargoProviderCodes.Dhl => _dhlCargoService.CreateCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Aras => _arasCargoService.CreateCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Yurtici => _yurticiCargoService.CreateCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Surat => _suratCargoService.CreateCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Hepsijet => _hepsijetCargoService.CreateCargoAsync(companyId, request, cancellationToken),
            _ => throw AppErrors.CargoProviderNotSupported(providerCode ?? string.Empty)
        };

    /// <summary>
    /// İade gönderisini ilgili firmada açar. Yalnızca DHL'nin ayrı iade ucu vardır; diğer firmalarda
    /// gönderi normal uçtan açılır, iade yönü karşı tarafın alıcı yazılmasıyla sağlanır ve
    /// firma iade etiketi adresi döndürmediği için takip numarası/URL'i döner.
    /// </summary>
    public async Task<CreateReturnCargoResponse> CreateReturnCargoAsync(
        Guid companyId,
        string providerCode,
        CreateReturnCargoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (CargoProviderCodes.Resolve(providerCode) == CargoProviderCodes.Dhl)
            return await _dhlCargoService.CreateReturnCargoAsync(companyId, request, cancellationToken);

        var created = await CreateCargoAsync(companyId, providerCode, ToCreateCargoRequest(request), cancellationToken);

        return new CreateReturnCargoResponse(
            created.ProviderCode,
            created.OrderNumber,
            created.ReferenceId,
            created.TrackingNumber,
            null,
            null,
            created.TrackingUrl,
            created.RawResponse);
    }

    /// <summary>Gönderiyi ilgili firmada iptal eder.</summary>
    public Task<CancelCargoResponse> CancelCargoAsync(
        Guid companyId,
        string providerCode,
        CancelCargoRequest request,
        CancellationToken cancellationToken = default)
        => CargoProviderCodes.Resolve(providerCode) switch
        {
            CargoProviderCodes.Dhl => _dhlCargoService.CancelCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Aras => _arasCargoService.CancelCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Yurtici => _yurticiCargoService.CancelCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Surat => _suratCargoService.CancelCargoAsync(companyId, request, cancellationToken),
            CargoProviderCodes.Hepsijet => _hepsijetCargoService.CancelCargoAsync(companyId, request, cancellationToken),
            _ => throw AppErrors.CargoProviderNotSupported(providerCode ?? string.Empty)
        };

    /// <summary>Gönderi hareketi sorgusu yalnızca DHL'de (MNG trackshipment) tanımlıdır.</summary>
    public bool SupportsTracking(string? providerCode) =>
        CargoProviderCodes.Resolve(providerCode) == CargoProviderCodes.Dhl;

    /// <summary>Gönderinin hareketlerini ilgili firmadan okur.</summary>
    public Task<List<CargoShipmentMovement>> GetShipmentMovementsAsync(
        Guid companyId,
        string providerCode,
        string referenceId,
        CancellationToken cancellationToken = default)
        => CargoProviderCodes.Resolve(providerCode) switch
        {
            CargoProviderCodes.Dhl => _dhlCargoService.GetShipmentMovementsAsync(companyId, referenceId, cancellationToken),
            _ => throw AppErrors.CargoProviderNotSupported(providerCode ?? string.Empty)
        };

    /// <summary>Sitenin yazdığı takip numarasıyla gönderinin hareketlerini ilgili firmadan okur.</summary>
    public Task<List<CargoShipmentMovement>> FindShipmentMovementsAsync(
        Guid companyId,
        string providerCode,
        string trackingNumber,
        CancellationToken cancellationToken = default)
        => CargoProviderCodes.Resolve(providerCode) switch
        {
            CargoProviderCodes.Dhl => _dhlCargoService.FindShipmentMovementsAsync(companyId, trackingNumber, cancellationToken),
            _ => throw AppErrors.CargoProviderNotSupported(providerCode ?? string.Empty)
        };

    /// <summary>
    /// İade isteğini normal gönderi isteğine çevirir: iadeyi teslim alacak taraf (şirket) alıcı olur.
    /// Alıcı verilmediyse gönderici yazılır; bu durumda firma reddederse hata gönderiyle birlikte döner.
    /// </summary>
    private static CreateCargoRequest ToCreateCargoRequest(CreateReturnCargoRequest request) => new()
    {
        Order = request.Order,
        Recipient = request.Receiver ?? request.Shipper,
        Pieces = request.Pieces
    };
}
