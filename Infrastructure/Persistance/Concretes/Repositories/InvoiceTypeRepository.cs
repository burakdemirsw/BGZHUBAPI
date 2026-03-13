using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class InvoiceTypeRepository : Repository<InvoiceType>, IInvoiceTypeRepository
    {
        public InvoiceTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
