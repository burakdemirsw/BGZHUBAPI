using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>Shopify'da tek müşteriye indirim kodu açar (izin: <c>write_discounts</c>; koleksiyonlar için <c>read_products</c>).</summary>
public interface IShopifyCouponService
{
    /// <summary>
    /// Kodu döner; indirimi istendiği gibi görünmeyen kod silinir ve dönmez. Shopify kabul etmezse
    /// <see cref="ShopifyRequestRejectedException"/>.
    /// </summary>
    Task<string> IssueAsync(Guid companyId, CustomerCouponRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CustomerCouponScope>> GetCollectionsAsync(Guid companyId, CancellationToken cancellationToken = default);
}
