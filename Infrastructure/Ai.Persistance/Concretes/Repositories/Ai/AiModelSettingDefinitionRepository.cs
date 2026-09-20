using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiModelSettingDefinitionRepository : Repository<AiModelSettingDefinition>, IAiModelSettingDefinitionRepository
    {
        public AiModelSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
