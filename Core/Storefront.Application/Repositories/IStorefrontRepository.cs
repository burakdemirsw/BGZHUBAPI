using Application.Repositories;
using Domain.Entities.Common;

namespace Storefront.Application.Repositories;

/// <summary>
/// Storefront tabloları için generic repository (StorefrontDbContext). Tablolar yalnız bu uygulamada
/// kullanıldığından tablo başına boş arayüz yazılmaz; açık generic olarak kaydedilir.
/// </summary>
public interface IStorefrontRepository<T> : IRepository<T> where T : BaseEntity
{
}
