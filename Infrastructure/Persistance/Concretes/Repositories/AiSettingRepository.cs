using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiSettingRepository : Repository<AiSetting>, IAiSettingRepository
    {
        public AiSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
