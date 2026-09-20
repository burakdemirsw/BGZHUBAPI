using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Repositories
{
    /// <summary>
    /// <see cref="IRepository{T}"/>'nin WMS bağlamı için implementasyonu.
    /// Ana sistemdeki Repository&lt;T&gt; doğrudan AIMessageDbContext'e bağlı olduğundan
    /// bağlam başına ayrı bir generic repository gerekir.
    /// </summary>
    public class WmsRepository<T> : IRepository<T> where T : BaseEntity
    {
        private readonly WmsDbContext _context;
        private readonly DbSet<T> _dbSet;

        public WmsRepository(WmsDbContext context)
        {
            _context = context;
            _dbSet = context.Set<T>();
        }

        public IQueryable<T> GetAll(bool tracking = true)
        {
            var query = _dbSet.AsQueryable();
            if (!tracking)
                query = query.AsNoTracking();
            return query;
        }

        public IQueryable<T> GetWhere(Expression<Func<T, bool>> predicate, bool tracking = true)
        {
            var query = _dbSet.Where(predicate);
            if (!tracking)
                query = query.AsNoTracking();
            return query;
        }

        public async Task<T> GetByIdAsync(Guid id)
        {
            return await _dbSet.FindAsync(id);
        }

        public async Task<T> GetSingleAsync(Expression<Func<T, bool>> predicate, bool tracking = true)
        {
            var query = _dbSet.AsQueryable();
            if (!tracking)
                query = query.AsNoTracking();
            return await query.FirstOrDefaultAsync(predicate);
        }

        public async Task<bool> AddAsync(T entity)
        {
            _dbSet.Add(entity);
            await Task.CompletedTask;
            return true;
        }

        public async Task<bool> AddRangeAsync(IEnumerable<T> entities)
        {
            _dbSet.AddRange(entities);
            await Task.CompletedTask;
            return true;
        }

        public bool Update(T entity)
        {
            _dbSet.Attach(entity);
            _context.Entry(entity).State = EntityState.Modified;
            return true;
        }

        public bool Remove(T entity)
        {
            _dbSet.Remove(entity);
            return true;
        }

        public bool RemoveRange(IEnumerable<T> entities)
        {
            _dbSet.RemoveRange(entities);
            return true;
        }

        public async Task<int> SaveChangesAsync()
        {
            return await _context.SaveChangesAsync();
        }
    }
}
