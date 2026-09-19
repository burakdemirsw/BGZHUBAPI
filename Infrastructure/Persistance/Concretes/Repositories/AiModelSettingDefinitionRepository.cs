using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiModelSettingDefinitionRepository : Repository<AiModelSettingDefinition>, IAiModelSettingDefinitionRepository
    {
        public AiModelSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
