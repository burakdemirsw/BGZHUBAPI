using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.ItemImport;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// Ürün kartının aktarım sonucunu dbo.WmsItemTransfers'a yazar (Ürünler → Ürün Aktarımları): ürün başına tek satır, ürün yeniden
    /// aktarıldıkça güncellenir. Kartın transaction'ı bittikten sonra çağrılır; yazılamazsa yalnız uygulama loguna düşer, aktarım durmaz.
    /// </summary>
    public sealed class WmsItemTransferRecorder(WmsDbContext context, ILogger<WmsItemTransferRecorder> logger)
    {
        private const int MaxCodeLength = 100;
        private const int MaxNameLength = 200;
        private const int MaxMessageLength = 1000;

        /// <summary>Aktarılan kart: uyarı varsa "uyarıyla aktarıldı" olarak yazılır.</summary>
        public Task RecordSuccessAsync(Guid companyId, Guid ownerId, string provider, WmsItemImportRequest request, WmsItemImportResult result,
            CancellationToken cancellationToken)
        {
            var status = result.Warnings.Count > 0 ? WmsItemTransferStatus.Warning : WmsItemTransferStatus.Succeeded;
            var message = result.Warnings.Count > 0 ? string.Join(Environment.NewLine, result.Warnings) : null;
            return RecordAsync(companyId, ownerId, provider, request, result, status, message, cancellationToken);
        }

        /// <summary>Aktarılamayan kart: önceki başarılı aktarımın ürün kodu ve sayıları korunur.</summary>
        public Task RecordFailureAsync(Guid companyId, Guid ownerId, string provider, WmsItemImportRequest request, string errorMessage,
            CancellationToken cancellationToken)
            => RecordAsync(companyId, ownerId, provider, request, null, WmsItemTransferStatus.Failed, errorMessage, cancellationToken);

        private async Task RecordAsync(Guid companyId, Guid ownerId, string provider, WmsItemImportRequest request, WmsItemImportResult? result,
            WmsItemTransferStatus status, string? message, CancellationToken cancellationToken)
        {
            var row = new Row(
                companyId,
                ownerId,
                WmsImportText.Truncate(provider, 30)!,
                WmsImportText.Truncate(request.ExternalProductId.Trim(), MaxCodeLength)!,
                WmsImportText.Truncate(WmsImportText.Trim(result?.ItemCode) ?? WmsImportText.Trim(request.ItemCode), MaxCodeLength),
                WmsImportText.Truncate(WmsImportText.Trim(request.Name), MaxNameLength),
                status,
                WmsImportText.Truncate(message, MaxMessageLength),
                result,
                DateTime.UtcNow);

            try
            {
                // Kartın izlenen kayıtları burada işe yaramaz; yeni satırla birlikte yeniden kaydedilmesinler.
                context.ChangeTracker.Clear();
                if (await UpdateAsync(row, cancellationToken) > 0)
                    return;

                try
                {
                    await InsertAsync(row, cancellationToken);
                }
                catch (DbUpdateException)
                {
                    // Aynı ürün başka bir aktarımda bu arada yazıldı (tekil anahtar): onun üzerine güncellenir.
                    context.ChangeTracker.Clear();
                    await UpdateAsync(row, cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                context.ChangeTracker.Clear();
                logger.LogWarning(ex, "WMS ürün aktarım sonucu yazılamadı. Company={CompanyId}, Provider={Provider}, Key={Key}",
                    companyId, row.Provider, row.ExternalId);
            }
        }

        private Task<int> UpdateAsync(Row row, CancellationToken cancellationToken)
        {
            var rows = context.Set<WmsItemTransfer>()
                .Where(x => x.CompanyId == row.CompanyId && x.SourceProvider == row.Provider && x.ExternalProductId == row.ExternalId);

            if (row.Result is not { } result)
            {
                return rows.ExecuteUpdateAsync(set => set
                    .SetProperty(x => x.ItemCode, x => x.ItemCode ?? row.ItemCode)
                    .SetProperty(x => x.ProductName, x => row.Name ?? x.ProductName)
                    .SetProperty(x => x.StatusCode, (byte)row.Status)
                    .SetProperty(x => x.Message, row.Message)
                    .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1)
                    .SetProperty(x => x.FailCount, x => x.FailCount + 1)
                    .SetProperty(x => x.LastAttemptDate, row.Now)
                    .SetProperty(x => x.LastUpdatedUserId, row.OwnerId)
                    .SetProperty(x => x.UpdatedDate, row.Now), cancellationToken);
            }

            return rows.ExecuteUpdateAsync(set => set
                .SetProperty(x => x.ItemCode, row.ItemCode)
                .SetProperty(x => x.ProductName, x => row.Name ?? x.ProductName)
                .SetProperty(x => x.StatusCode, (byte)row.Status)
                .SetProperty(x => x.Message, row.Message)
                .SetProperty(x => x.IsCreated, result.IsCreated)
                .SetProperty(x => x.VariantCount, result.VariantCount)
                .SetProperty(x => x.CreatedVariantCount, result.CreatedVariantCount)
                .SetProperty(x => x.CreatedBarcodeCount, result.CreatedBarcodeCount)
                .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1)
                .SetProperty(x => x.FailCount, 0)
                .SetProperty(x => x.LastAttemptDate, row.Now)
                .SetProperty(x => x.LastSuccessDate, row.Now)
                .SetProperty(x => x.LastUpdatedUserId, row.OwnerId)
                .SetProperty(x => x.UpdatedDate, row.Now), cancellationToken);
        }

        private async Task InsertAsync(Row row, CancellationToken cancellationToken)
        {
            var result = row.Result;
            var entity = new WmsItemTransfer
            {
                Id = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                SourceProvider = row.Provider,
                ExternalProductId = row.ExternalId,
                ItemCode = row.ItemCode,
                ProductName = row.Name,
                StatusCode = (byte)row.Status,
                Message = row.Message,
                IsCreated = result?.IsCreated ?? false,
                VariantCount = result?.VariantCount ?? 0,
                CreatedVariantCount = result?.CreatedVariantCount ?? 0,
                CreatedBarcodeCount = result?.CreatedBarcodeCount ?? 0,
                AttemptCount = 1,
                FailCount = result is null ? 1 : 0,
                LastAttemptDate = row.Now,
                LastSuccessDate = result is null ? null : row.Now,
                CreatedUserId = row.OwnerId,
                LastUpdatedUserId = row.OwnerId,
                CreatedDate = row.Now,
                UpdatedDate = row.Now
            };

            context.Add(entity);
            await context.SaveChangesAsync(cancellationToken);
            context.Entry(entity).State = EntityState.Detached;
        }

        private sealed record Row(
            Guid CompanyId,
            Guid OwnerId,
            string Provider,
            string ExternalId,
            string? ItemCode,
            string? Name,
            WmsItemTransferStatus Status,
            string? Message,
            WmsItemImportResult? Result,
            DateTime Now);
    }
}
