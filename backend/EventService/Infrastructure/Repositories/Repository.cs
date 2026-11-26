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

        public async Task<TEntity?> GetByIdAsync(Guid id, Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => await Existing(predicate).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public async Task<ICollection<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => await Existing(predicate).ToListAsync(cancellationToken);

        public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
            => await _dbSet.AddAsync(entity, cancellationToken);

        public void Update(TEntity entity)
        {
            entity.UpdateTimestamp();
            _dbSet.Update(entity);
        }

        public void Remove(TEntity entity)
        {
            entity.MarkAsDeleted();
            _dbSet.Update(entity);
        }

        public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => await _context.SaveChangesAsync(cancellationToken);

        private IQueryable<TEntity> Existing(Expression<Func<TEntity, bool>>? predicate)
        {
            var query = _dbSet.Where(x => !x.IsDeleted);

            return predicate is null ? query : query.Where(predicate);
        }
    }
}
