using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiProviderSettingDefinitionRepository : Repository<AiProviderSettingDefinition>, IAiProviderSettingDefinitionRepository
    {
        public AiProviderSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
