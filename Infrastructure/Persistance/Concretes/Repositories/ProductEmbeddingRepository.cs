using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    /// <summary>
    /// ProductEmbedding repository implementasyonu.
    /// </summary>
    public class ProductEmbeddingRepository : Repository<ProductEmbedding>, IRepository<ProductEmbedding>
    {
        public ProductEmbeddingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
