using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    /// <summary>
    /// Product repository implementasyonu.
    /// </summary>
    public class ProductRepository : Repository<Product>, IRepository<Product>
    {
        public ProductRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
