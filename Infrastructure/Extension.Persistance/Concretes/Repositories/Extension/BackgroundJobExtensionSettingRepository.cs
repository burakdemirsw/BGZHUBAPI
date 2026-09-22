using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class BackgroundJobExtensionSettingRepository : Repository<BackgroundJobExtensionSetting>, IBackgroundJobExtensionSettingRepository
    {
        public BackgroundJobExtensionSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
