using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiProviderSettingRepository : Repository<AiProviderSetting>, IAiProviderSettingRepository
    {
        public AiProviderSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
