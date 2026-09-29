using System;
using System.Linq;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Repositories;
using Extension.Application.Services.Cargo;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// <see cref="ICargoShipmentService"/> implementasyonu: firmada açılan gönderiyi CargoShipments'a yazar,
/// iptalde aynı satırı işaretler.
/// </summary>
public class CargoShipmentService : ICargoShipmentService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CargoShipmentService> _logger;

    public CargoShipmentService(IServiceScopeFactory scopeFactory, ILogger<CargoShipmentService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task RecordAsync(CargoShipmentEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        try
        {
            // Ayrı scope: kayıt başarısız olursa çağıranın DbContext'inde bozuk kayıt takılı kalmasın.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var extensionId = await ResolveExtensionIdAsync(scope, entry.ProviderCode);
            if (extensionId is null)
            {
                _logger.LogWarning(
                    "Kargo gönderisi kaydedilemedi, extension tanımı yok. Provider={Provider}, ReferenceId={ReferenceId}",
                    entry.ProviderCode, entry.ReferenceId);
                return;
            }

            var repository = scope.ServiceProvider.GetRequiredService<ICargoShipmentRepository>();
            var now = DateTime.UtcNow;

            await repository.AddAsync(new CargoShipment
            {
                Id = Guid.NewGuid(),
                CompanyId = entry.CompanyId,
                ExtensionId = extensionId.Value,
                OrderNumber = entry.OrderNumber,
                ReferenceId = entry.ReferenceId,
                IsReturn = entry.IsReturn,
                TrackingNumber = entry.TrackingNumber,
                TrackingUrl = entry.TrackingUrl,
                BarcodeZplCode = entry.BarcodeZplCode,
                PackagingType = entry.PackagingType,
                PaymentType = entry.PaymentType,
                IsCashOnDelivery = entry.IsCashOnDelivery,
                CodAmount = entry.CodAmount,
                PieceCount = entry.PieceCount,
                Desi = entry.Desi,
                Kg = entry.Kg,
                IsCancelled = false,
                CreatedDate = now,
                UpdatedDate = now
            });

            await repository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Kargo gönderisi kaydedilemedi. Provider={Provider}, ReferenceId={ReferenceId}, TrackingNumber={TrackingNumber}",
                entry.ProviderCode, entry.ReferenceId, entry.TrackingNumber);
        }
    }

    /// <inheritdoc />
    public async Task MarkCancelledAsync(Guid companyId, string providerCode, string referenceId)
    {
        if (string.IsNullOrWhiteSpace(referenceId))
            return;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var extensionId = await ResolveExtensionIdAsync(scope, providerCode);
            if (extensionId is null)
                return;

            var repository = scope.ServiceProvider.GetRequiredService<ICargoShipmentRepository>();
            var reference = referenceId.Trim();

            var shipment = await repository
                .GetWhere(x => x.CompanyId == companyId
                            && x.ExtensionId == extensionId.Value
                            && x.ReferenceId == reference
                            && !x.IsCancelled)
                .FirstOrDefaultAsync();

            if (shipment is null)
                return;

            var now = DateTime.UtcNow;
            shipment.IsCancelled = true;
            shipment.CancelledDate = now;
            shipment.UpdatedDate = now;

            repository.Update(shipment);
            await repository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Kargo gönderisi iptal olarak işaretlenemedi. Provider={Provider}, ReferenceId={ReferenceId}",
                providerCode, referenceId);
        }
    }

    /// <summary>
    /// Firma kodu veritabanında serbest yazılır ("dhl kargo"); tam eşleşme yoksa kanonik koda
    /// çevirip aranır, böylece kayıt yazım farkı yüzünden düşmez.
    /// </summary>
    private static async Task<Guid?> ResolveExtensionIdAsync(AsyncServiceScope scope, string providerCode)
    {
        var extensionDefinitionRepository = scope.ServiceProvider.GetRequiredService<IExtensionDefinitionRepository>();
        var code = providerCode.Trim().ToLower();

        var extensionId = await extensionDefinitionRepository
            .GetWhere(x => x.Code.ToLower() == code, tracking: false)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync();

        if (extensionId is not null)
            return extensionId;

        var canonicalCode = CargoProviderCodes.Resolve(code);
        if (canonicalCode is null)
            return null;

        var definitions = await extensionDefinitionRepository
            .GetWhere(x => x.IsActive, tracking: false)
            .Select(x => new { x.Id, x.Code })
            .ToListAsync();

        return definitions
            .Where(x => CargoProviderCodes.Resolve(x.Code) == canonicalCode)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefault();
    }
}
