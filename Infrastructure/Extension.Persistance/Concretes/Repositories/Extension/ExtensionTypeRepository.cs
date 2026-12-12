using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionTypeRepository : Repository<ExtensionType>, IExtensionTypeRepository
    {
        public ExtensionTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
