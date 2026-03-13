using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class UserInvoiceRepository : Repository<UserInvoice>, IUserInvoiceRepository
    {
        public UserInvoiceRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
