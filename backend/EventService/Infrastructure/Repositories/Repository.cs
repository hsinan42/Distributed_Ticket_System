using System.Linq.Expressions;
using EventService.Business.Abstractions;
using EventService.Domain.Entities;
using EventService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventService.Infrastructure.Repositories
{
    public class Repository<TEntity> : IRepository<TEntity> where TEntity : BaseEntity
    {
        protected readonly EventDbContext _context;
        protected readonly DbSet<TEntity> _dbSet;

        public Repository(EventDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _dbSet = _context.Set<TEntity>();
        }

        public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
        {
            entity.CreateTimestamp();
            await _dbSet.AddAsync(entity, cancellationToken);
        }

        public async Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default)
        {
            entity.MarkAsDeleted();
            _dbSet.Update(entity);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task<ICollection<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        {
            IQueryable<TEntity> query = _dbSet.AsQueryable();
            
            query = query.Where(x => !x.IsDeleted);

            if (predicate != null)
            {
                query = query.Where(predicate);
            }

            return await query.ToListAsync(cancellationToken);
        }

        public async Task<TEntity?> GetByIdAsync(Guid id, Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        {
            IQueryable<TEntity> query = _dbSet.AsQueryable();

            query = query.Where(x => !x.IsDeleted);

            if (predicate != null)
            {
                query = query.Where(predicate);
            }

            return await query.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        public IQueryable<TEntity> Query(bool asNoTracking = true)
        {
            IQueryable<TEntity> query = _dbSet.AsQueryable();

            query = query.Where(x => !x.IsDeleted);

            if (asNoTracking)
            {
                query = query.AsNoTracking();
            }

            return query;
        }

        public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        public void Update(TEntity entity, CancellationToken cancellationToken = default)
        {
            entity.UpdateTimestamp();
            _dbSet.Update(entity);
        }
    }
}