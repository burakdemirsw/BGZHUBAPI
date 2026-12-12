using Application.Repositories;
using Domain.Entities.Common;

namespace OrderSms.Application.Repositories;

/// <summary>
/// E-Ticaret SMS tabloları için generic repository (OrderSmsDbContext). Tablolar yalnız bu uygulamada kullanıldığından
/// tablo başına boş arayüz yazılmaz; açık generic olarak kaydedilir.
/// </summary>
public interface IOrderSmsRepository<T> : IRepository<T> where T : BaseEntity
{
}
