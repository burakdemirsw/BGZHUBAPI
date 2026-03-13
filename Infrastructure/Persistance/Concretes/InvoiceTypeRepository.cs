using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class InvoiceTypeRepository : Repository<InvoiceType>, IInvoiceTypeRepository
    {
        public InvoiceTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
