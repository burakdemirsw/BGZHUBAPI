using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PushNotificationLogRepository : Repository<PushNotificationLog>, IPushNotificationLogRepository
    {
        public PushNotificationLogRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
