using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ExtensionDefinitionRepository : Repository<ExtensionDefinition>, IExtensionDefinitionRepository
    {
        public ExtensionDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
