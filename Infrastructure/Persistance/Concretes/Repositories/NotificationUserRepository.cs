using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class NotificationUserRepository : Repository<NotificationUser>, INotificationUserRepository
    {
        public NotificationUserRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
