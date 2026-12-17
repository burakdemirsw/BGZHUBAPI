using Application.Repositories;
using Domain.Entities.Common;

namespace CartReminder.Application.Repositories;

/// <summary>
/// Sepet Hatırlatma varlıkları için repository sözleşmesi. Mevcut <see cref="IRepository{T}"/> genişletilir; yeni üye eklenmez. Ayrı
/// arayüz, DI'da CartReminderDbContext'e bağlı implementasyonun ana sisteminkiyle çakışmamasını sağlar.
/// </summary>
public interface ICartReminderRepository<T> : IRepository<T> where T : BaseEntity
{
}
