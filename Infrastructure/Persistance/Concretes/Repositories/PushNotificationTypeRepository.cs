using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PushNotificationTypeRepository : Repository<PushNotificationType>, IPushNotificationTypeRepository
    {
        public PushNotificationTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
