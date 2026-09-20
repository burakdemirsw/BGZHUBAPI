using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionDefinitionRepository : Repository<ExtensionDefinition>, IExtensionDefinitionRepository
    {
        public ExtensionDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
