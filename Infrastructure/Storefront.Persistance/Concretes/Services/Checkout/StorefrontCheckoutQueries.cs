using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>Sipariş tamamlama servislerinin ortak sorguları.</summary>
internal static class StorefrontCheckoutQueries
{
    /// <summary>Oturumun açık sepeti, satırlarıyla (takipli).</summary>
    public static Task<StorefrontCart?> GetOpenCartAsync(this IStorefrontRepository<StorefrontCart> carts, Guid sessionId, CancellationToken cancellationToken)
        => carts
            .GetWhere(c => c.SessionId == sessionId && c.StatusCode == StorefrontCodes.CartStatuses.Open)
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(cancellationToken);
}
