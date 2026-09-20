using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionSettingDefinitionRepository : Repository<ExtensionSettingDefinition>, IExtensionSettingDefinitionRepository
    {
        public ExtensionSettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
