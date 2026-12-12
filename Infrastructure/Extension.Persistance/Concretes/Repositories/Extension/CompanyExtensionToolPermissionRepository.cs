using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class CompanyExtensionToolPermissionRepository : Repository<CompanyExtensionToolPermission>, ICompanyExtensionToolPermissionRepository
    {
        public CompanyExtensionToolPermissionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
