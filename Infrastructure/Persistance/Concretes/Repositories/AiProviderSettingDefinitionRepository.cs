using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiProviderSettingDefinitionRepository : Repository<AiProviderSettingDefinition>, IAiProviderSettingDefinitionRepository
    {
        public AiProviderSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
