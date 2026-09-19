using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiModelSettingRepository : Repository<AiModelSetting>, IAiModelSettingRepository
    {
        public AiModelSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
