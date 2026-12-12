using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionDefinitionTypeRepository : Repository<ExtensionDefinitionType>, IExtensionDefinitionTypeRepository
    {
        public ExtensionDefinitionTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
