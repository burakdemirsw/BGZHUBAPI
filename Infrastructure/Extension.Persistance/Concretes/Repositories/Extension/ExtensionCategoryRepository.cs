using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionCategoryRepository : Repository<ExtensionCategory>, IExtensionCategoryRepository
    {
        public ExtensionCategoryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
