using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class RequestCategoryRepository : Repository<RequestCategory>, IRequestCategoryRepository
    {
        public RequestCategoryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
