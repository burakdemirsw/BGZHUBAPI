using System;
using System.Linq;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// Kargo oluşturma/iptal denemelerini CargoLogs tablosuna yazar.
/// </summary>
public class CargoLogService : ICargoLogService
{
    private const int MaxJsonLength = 10000;
    private const int MaxErrorLength = 2000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CargoLogService> _logger;

    public CargoLogService(IServiceScopeFactory scopeFactory, ILogger<CargoLogService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>
    /// Log kaydını ayrı scope'ta yazar; yazılamazsa yalnızca ILogger'a düşer, çağıranı bozmaz.
    /// </summary>
    public async Task LogAsync(CargoLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        try
        {
            // Ayrı scope: log yazımı başarısız olursa çağıranın DbContext'inde bozuk kayıt takılı kalmasın.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var extensionDefinitionRepository = scope.ServiceProvider.GetRequiredService<IExtensionDefinitionRepository>();
            var cargoLogRepository = scope.ServiceProvider.GetRequiredService<ICargoLogRepository>();

            var providerCode = entry.ProviderCode.Trim().ToLower();
            var extensionId = await extensionDefinitionRepository
                .GetWhere(x => x.Code.ToLower() == providerCode, tracking: false)
                .Select(x => (Guid?)x.Id)
                .FirstOrDefaultAsync();

            if (extensionId is null)
            {
                _logger.LogWarning(
                    "Kargo logu yazılamadı, extension tanımı yok. Provider={Provider}, Operation={Operation}, ReferenceId={ReferenceId}, Error={Error}",
                    entry.ProviderCode, entry.OperationCode, entry.ReferenceId, entry.ErrorMessage);
                return;
            }

            var now = DateTime.UtcNow;
            await cargoLogRepository.AddAsync(new CargoLog
            {
                Id = Guid.NewGuid(),
                CompanyId = entry.CompanyId,
                ExtensionId = extensionId.Value,
                OperationCode = entry.OperationCode,
                OrderNumber = entry.OrderNumber,
                ReferenceId = entry.ReferenceId,
                IsSuccess = entry.IsSuccess,
                TrackingNumber = entry.TrackingNumber,
                ErrorCode = entry.ErrorCode,
                ErrorMessage = Truncate(entry.ErrorMessage, MaxErrorLength),
                RequestJson = Truncate(entry.RequestJson, MaxJsonLength),
                ResponseJson = Truncate(entry.ResponseJson, MaxJsonLength),
                DurationMs = entry.DurationMs,
                CreatedDate = now,
                UpdatedDate = now
            });
            await cargoLogRepository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Kargo logu yazılamadı. Provider={Provider}, Operation={Operation}, ReferenceId={ReferenceId}, IsSuccess={IsSuccess}, Error={Error}",
                entry.ProviderCode, entry.OperationCode, entry.ReferenceId, entry.IsSuccess, entry.ErrorMessage);
        }
    }

    private static string? Truncate(string? value, int maxLength)
        => value is { Length: > 0 } && value.Length > maxLength ? value[..maxLength] : value;
}
