using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Sipariş satırlarının iade talebine girmiş adedini <c>dbo.WmsReturnClaimLines</c>'tan hesaplar.
    /// Talep oluşturma (<see cref="WmsReturnClaimService"/>) bu servisi kendi transaction'ı içinde de
    /// çağırır: ikisi de istek kapsamındaki aynı <see cref="WmsDbContext"/>'i kullandığı için sorgu
    /// açık transaction'a katılır ve sipariş kilidi altında güncel adedi okur.
    /// </summary>
    public sealed class WmsOrderReturnClaimQuantityService : IOrderReturnClaimQuantityService
    {
        /// <summary>dbo.WmsReturnClaimStatus: 9 İptal. Adedi yalnızca iptal edilen talep serbest bırakır.</summary>
        private const byte CancelledStatusCode = 9;

        private readonly WmsDbContext _context;

        public WmsOrderReturnClaimQuantityService(WmsDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<Dictionary<int, int>> GetClaimedQuantitiesAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<OrderReturnLineReference> lines,
            CancellationToken cancellationToken = default)
        {
            var claimed = lines
                .Select(line => line.LineId)
                .Distinct()
                .ToDictionary(lineId => lineId, _ => 0);

            var normalizedOrderNumber = orderNumber?.Trim();
            if (claimed.Count == 0 || string.IsNullOrWhiteSpace(normalizedOrderNumber))
                return claimed;

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (extensionCode is null)
                return claimed;

            var claimLines = await (
                    from claim in _context.Set<WmsReturnClaim>().AsNoTracking()
                    join line in _context.Set<WmsReturnClaimLine>().AsNoTracking()
                        on claim.Id equals line.ClaimHeaderId
                    where claim.CompanyId == companyId
                          && claim.ExtensionCode == extensionCode
                          && claim.OrderNumber == normalizedOrderNumber
                          && claim.StatusCode != CancelledStatusCode
                    select new ClaimedLine(line.ExternalClaimLineId, line.Barcode, line.Quantity))
                .ToListAsync(cancellationToken);

            Allocate(claimed, lines, claimLines);
            return claimed;
        }

        /// <summary>
        /// Talep satırlarını sipariş satırlarına dağıtır: önce satır kimliğiyle, kimliği olmayan (ya da
        /// siparişte bulunmayan) satırlar barkodla. Aynı barkod birden çok satırdaysa adedi henüz dolmamış
        /// ilk satıra yazılır, böylece aynı ürünün ikinci satırı boşuna kapanmaz.
        /// </summary>
        private static void Allocate(
            Dictionary<int, int> claimed,
            IReadOnlyCollection<OrderReturnLineReference> lines,
            List<ClaimedLine> claimLines)
        {
            var unmatched = new List<ClaimedLine>();

            foreach (var claimLine in claimLines)
            {
                if (int.TryParse(claimLine.OrderLineId?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lineId)
                    && claimed.ContainsKey(lineId))
                {
                    claimed[lineId] += claimLine.Quantity;
                }
                else
                {
                    unmatched.Add(claimLine);
                }
            }

            foreach (var claimLine in unmatched.Where(l => !string.IsNullOrWhiteSpace(l.Barcode)))
            {
                var barcode = claimLine.Barcode!.Trim();
                var candidates = lines
                    .Where(l => string.Equals(l.Barcode?.Trim(), barcode, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var target = candidates.FirstOrDefault(l => claimed[l.LineId] < l.Quantity) ?? candidates.FirstOrDefault();
                if (target is not null)
                    claimed[target.LineId] += claimLine.Quantity;
            }
        }

        /// <summary>İptal edilmemiş bir talepteki satır: sipariş satırı kimliği, barkod ve adet.</summary>
        private sealed record ClaimedLine(string? OrderLineId, string? Barcode, int Quantity);
    }
}
