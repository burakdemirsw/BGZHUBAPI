using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ExtensionSettingDefinitionRepository : Repository<ExtensionSettingDefinition>, IExtensionSettingDefinitionRepository
    {
        public ExtensionSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
