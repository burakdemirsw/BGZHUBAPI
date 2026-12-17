using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using CartReminder.Application.Repositories;
using CartReminder.Persistance.Context;
using Domain.Entities.Common;
using Microsoft.EntityFrameworkCore;

namespace CartReminder.Persistance.Concretes.Repositories;

/// <summary>
/// <see cref="ICartReminderRepository{T}"/>'nin CartReminderDbContext implementasyonu. Ana sistemdeki Repository&lt;T&gt;
/// AIMessageDbContext'e bağlı olduğundan bağlam başına ayrı generic repository gerekir (OrderSmsRepository ile aynı).
/// </summary>
public class CartReminderRepository<T> : ICartReminderRepository<T> where T : BaseEntity
{
    private readonly CartReminderDbContext _context;
    private readonly DbSet<T> _dbSet;

    public CartReminderRepository(CartReminderDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public IQueryable<T> GetAll(bool tracking = true)
        => tracking ? _dbSet.AsQueryable() : _dbSet.AsNoTracking();

    public IQueryable<T> GetWhere(Expression<Func<T, bool>> predicate, bool tracking = true)
        => tracking ? _dbSet.Where(predicate) : _dbSet.AsNoTracking().Where(predicate);

    public async Task<T> GetByIdAsync(Guid id)
        => (await _dbSet.FindAsync(id))!;

    public async Task<T> GetSingleAsync(Expression<Func<T, bool>> predicate, bool tracking = true)
        => (await GetAll(tracking).FirstOrDefaultAsync(predicate))!;

    public Task<bool> AddAsync(T entity)
    {
        _dbSet.Add(entity);
        return Task.FromResult(true);
    }

    public Task<bool> AddRangeAsync(IEnumerable<T> entities)
    {
        _dbSet.AddRange(entities);
        return Task.FromResult(true);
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

    public Task<int> SaveChangesAsync()
        => _context.SaveChangesAsync();
}
