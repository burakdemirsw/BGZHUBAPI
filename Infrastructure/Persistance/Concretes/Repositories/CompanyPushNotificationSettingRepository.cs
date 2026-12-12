using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanyPushNotificationSettingRepository : Repository<CompanyPushNotificationSetting>, ICompanyPushNotificationSettingRepository
    {
        public CompanyPushNotificationSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
