using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class BackgroundJobSettingRepository : Repository<BackgroundJobSetting>, IBackgroundJobSettingRepository
    {
        public BackgroundJobSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
