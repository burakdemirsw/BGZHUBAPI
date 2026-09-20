using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiProviderSettingRepository : Repository<AiProviderSetting>, IAiProviderSettingRepository
    {
        public AiProviderSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
