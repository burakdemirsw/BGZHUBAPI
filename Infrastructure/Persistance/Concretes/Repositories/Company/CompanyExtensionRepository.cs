using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanyExtensionRepository : Repository<CompanyExtension>, ICompanyExtensionRepository
    {
        public CompanyExtensionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
