using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Services.Cargo;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <inheritdoc />
public sealed class OrderCargoTrackingService(
    ISiteCargoMappingReader mappingReader,
    ICargoSenderService cargoSenderService,
    ILogger<OrderCargoTrackingService> logger) : IOrderCargoTrackingService
{
    /// <summary>Kargo firması bu sürede cevap vermezse hareketler alınamadı sayılır; sohbet ve ekran daha uzun beklemez.</summary>
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public async Task<OrderCargoTracking?> GetTrackingAsync(
        Guid companyId,
        Guid siteCompanyExtensionId,
        OrderCargoShipment shipment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shipment);

        var trackingNumber = shipment.TrackingNumber?.Trim();
        if (string.IsNullOrEmpty(trackingNumber) || string.IsNullOrWhiteSpace(shipment.SiteCargoCode))
            return null;

        SiteCargoMatch? cargo;
        try
        {
            cargo = await mappingReader.FindAsync(companyId, siteCompanyExtensionId, shipment.SiteCargoCode, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Kargo eşlemesi okunamadı. CompanyId={CompanyId}, Order={OrderNumber}", companyId, shipment.OrderNumber);
            return null;
        }

        if (cargo is null || !cargoSenderService.SupportsTracking(cargo.ProviderCode))
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(QueryTimeout);
        try
        {
            var movements = await cargoSenderService.FindShipmentMovementsAsync(companyId, cargo.ProviderCode, trackingNumber, timeout.Token);
            return new OrderCargoTracking(cargo.Name, false, movements);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Hata kargo servisinde loglanır; zaman aşımı yalnız burada görünür.
            logger.LogWarning(ex, "Siparişin kargo hareketleri okunamadı. CompanyId={CompanyId}, Order={OrderNumber}", companyId, shipment.OrderNumber);
            return new OrderCargoTracking(cargo.Name, true, []);
        }
    }
}
