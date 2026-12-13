using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class NotificationInboxRepository : Repository<NotificationInboxItem>, INotificationInboxRepository
    {
        public NotificationInboxRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
