using System.Linq.Expressions;
using EventService.Domain.Entities;

namespace EventService.Business.Abstractions;

/// <summary>
/// Basic access to soft-deletable entities. Deleted rows are never returned, and nothing is
/// written until <see cref="SaveChangesAsync"/> is called.
/// </summary>
public interface IRepository<TEntity> where TEntity : BaseEntity
{
    Task<TEntity?> GetByIdAsync(
        Guid id,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task<ICollection<TEntity>> GetAllAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default);

    void Update(TEntity entity);

    /// <summary>Soft delete: the row stays in the database but is hidden.</summary>
    void Remove(TEntity entity);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
