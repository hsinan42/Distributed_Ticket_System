using System.Linq.Expressions;
using ReservationService.Domain.Entities;

namespace ReservationService.Business.Abstractions
{
    public interface IRepository<TEntity> where TEntity : BaseEntity
    {
    Task<TEntity?> GetByIdAsync(
        Guid id,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task<ICollection<TEntity>> GetAllAsync(
        Expression<Func<TEntity, bool>>? predicate,
        CancellationToken cancellationToken = default);

    IQueryable<TEntity> Query(bool asNoTracking = true);

    Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default);
    
    void Update(
        TEntity entity,
        CancellationToken cancellationToken = default);
    Task DeleteAsync(
        TEntity entity,
        CancellationToken cancellationToken = default);
    
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}