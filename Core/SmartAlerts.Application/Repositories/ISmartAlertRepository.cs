using Application.Repositories;
using Domain.Entities.Common;

namespace SmartAlerts.Application.Repositories;

/// <summary>
/// Akıllı Uyarılar tabloları için generic repository (SmartAlertsDbContext). Tablolar yalnız bu uygulamada kullanıldığından
/// tablo başına boş arayüz yazılmaz; açık generic olarak kaydedilir.
/// </summary>
public interface ISmartAlertRepository<T> : IRepository<T> where T : BaseEntity
{
}
