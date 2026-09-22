using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class BackgroundJobSettingDefinitionRepository : Repository<BackgroundJobSettingDefinition>, IBackgroundJobSettingDefinitionRepository
    {
        public BackgroundJobSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
