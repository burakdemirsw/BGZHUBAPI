using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiAppModelSettingRepository : Repository<AiAppModelSetting>, IAiAppModelSettingRepository
    {
        public AiAppModelSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
