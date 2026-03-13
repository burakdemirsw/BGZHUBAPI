using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class RequestCategoryRepository : Repository<RequestCategory>, IRequestCategoryRepository
    {
        public RequestCategoryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
