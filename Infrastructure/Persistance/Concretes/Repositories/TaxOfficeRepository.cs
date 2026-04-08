using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class TaxOfficeRepository : Repository<TaxOffice>, ITaxOfficeRepository
    {
        public TaxOfficeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
