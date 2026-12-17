using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Sohbetten gelen satış servislerinin ortak sorguları. Sipariş, sipariş numarası (<c>SiparisNo</c>) ya da sitenin iç numarası
/// (<c>ID</c>) ile bulunur: tarayıcının bildirdiği ikisinden biri olabilir.
/// </summary>
internal static partial class StorefrontAttributionQueries
{
    /// <summary>Kaydedilebilecek en yüksek tutar; üstü tarayıcıdan gelen bozuk / sahte bilgidir.</summary>
    public const decimal MaxAmount = 10_000_000m;

    /// <summary>Siparişin sohbet kaydı (takipli); iki kayıt varsa tarayıcının bildirdiği.</summary>
    public static Task<StorefrontAttributedOrder?> FindOrderAsync(
        this IStorefrontRepository<StorefrontAttributedOrder> orders, Guid companyId, string number, string? externalId, CancellationToken cancellationToken)
        => orders
            .GetWhere(a => a.CompanyId == companyId
                && (a.OrderNumber == number || a.ExternalOrderId == number
                    || (externalId != null && (a.OrderNumber == externalId || a.ExternalOrderId == externalId))))
            .OrderBy(a => a.MatchType == StorefrontAttributionCodes.MatchTypes.Site ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Sipariş sohbetin içinde verildi; o "sohbette verilen" olarak ayrı sayılır.</summary>
    public static Task<bool> IsChatOrderAsync(
        this IStorefrontRepository<StorefrontOrder> orders, Guid companyId, string number, string? externalId, CancellationToken cancellationToken)
        => orders
            .GetWhere(o => o.CompanyId == companyId
                && (o.ExternalOrderNumber == number || o.ExternalOrderId == number
                    || (externalId != null && (o.ExternalOrderNumber == externalId || o.ExternalOrderId == externalId))), tracking: false)
            .AnyAsync(cancellationToken);

    /// <summary>Boşluksuz harf, rakam ve - _ . / #; en fazla 64 karakter. Uymayan numarada null.</summary>
    public static string? NormalizeOrderNumber(string? value)
    {
        var text = value?.Trim();
        return !string.IsNullOrEmpty(text) && text.Length <= StorefrontAttributedOrderConfiguration.MaxOrderNumberLength && OrderNumberPattern().IsMatch(text)
            ? text
            : null;
    }

    [GeneratedRegex(@"^[\p{L}\p{Nd}\-_./#]+$", RegexOptions.CultureInvariant)]
    private static partial Regex OrderNumberPattern();
}
