using System;
using System.Linq;
using System.Linq.Expressions;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>Liste servislerinin ortak sıralama/sayfalama kısaltmaları.</summary>
    internal static class WmsQueryableExtensions
    {
        /// <summary>İstekteki yön bayrağına göre artan ya da azalan sıralar.</summary>
        public static IOrderedQueryable<T> OrderByDirection<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> keySelector, bool descending) =>
            descending ? query.OrderByDescending(keySelector) : query.OrderBy(keySelector);

        /// <summary>İkincil sıralama anahtarını aynı yön bayrağıyla ekler.</summary>
        public static IOrderedQueryable<T> ThenByDirection<T, TKey>(this IOrderedQueryable<T> query, Expression<Func<T, TKey>> keySelector, bool descending) =>
            descending ? query.ThenByDescending(keySelector) : query.ThenBy(keySelector);

        /// <summary>Normalize edilmiş sayfa numarası ve boyutuyla sayfayı keser.</summary>
        public static IQueryable<T> Page<T>(this IQueryable<T> query, int pageNumber, int pageSize) =>
            query.Skip((pageNumber - 1) * pageSize).Take(pageSize);
    }
}
