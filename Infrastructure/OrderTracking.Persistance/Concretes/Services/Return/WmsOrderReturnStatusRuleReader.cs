using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsOrderReturnStatusRuleReader : IOrderReturnStatusRuleReader
    {
        private readonly WmsHubDbContext _context;

        public WmsOrderReturnStatusRuleReader(WmsHubDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public Task<OrderReturnStatusRule?> GetAsync(
            Guid companyId,
            string extensionCode,
            CancellationToken cancellationToken = default)
            => _context.Set<WmsReturnClaimOrderStatusSetting>().AsNoTracking()
                .Where(s => s.CompanyId == companyId
                         && _context.Set<ExtensionRef>().Any(e => e.Id == s.ExtensionId && e.Code == extensionCode))
                .Select(s => new OrderReturnStatusRule(
                    s.IsEnabled,
                    s.RequestedStatusCode,
                    s.PartialRequestedStatusCode,
                    s.ApprovedStatusCode,
                    s.RejectedStatusCode))
                .FirstOrDefaultAsync(cancellationToken);
    }
}
