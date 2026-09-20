using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ExtensionFunctionToolRepository : Repository<ExtensionFunctionTool>, IExtensionFunctionToolRepository
    {
        public ExtensionFunctionToolRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
