using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Linq.Expressions;
using Application.Repositories;
using Domain.Entities.Common;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class Repository<T> : IRepository<T> where T : BaseEntity
    {
        private readonly AIMessageDbContext _context;
        private readonly DbSet<T> _dbSet;

        public Repository(AIMessageDbContext context)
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

        public T GetById(Guid id)
        {
            return _dbSet.Find(id);
        }

        public T GetSingle(Expression<Func<T, bool>> predicate, bool tracking = true)
        {
            var query = _dbSet.AsQueryable();
            if (!tracking)
                query = query.AsNoTracking();
            return query.FirstOrDefault(predicate);
        }

        public bool Add(T entity)
        {
            _dbSet.Add(entity);
            return true;
        }

        public bool AddRange(IEnumerable<T> entities)
        {
            _dbSet.AddRange(entities);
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

        public int SaveChanges()
        {
            return _context.SaveChanges();
        }
    }
}
