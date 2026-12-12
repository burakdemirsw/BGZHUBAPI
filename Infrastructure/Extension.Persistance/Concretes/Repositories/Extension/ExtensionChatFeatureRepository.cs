using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionChatFeatureRepository : Repository<ExtensionChatFeature>, IExtensionChatFeatureRepository
    {
        public ExtensionChatFeatureRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
