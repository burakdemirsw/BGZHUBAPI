using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionSettingCategoryRepository : Repository<ExtensionSettingCategory>, IExtensionSettingCategoryRepository
    {
        public ExtensionSettingCategoryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
