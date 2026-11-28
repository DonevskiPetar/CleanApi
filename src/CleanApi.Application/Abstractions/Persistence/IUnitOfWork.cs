namespace CleanApi.Application.Abstractions.Persistence;

/// <summary>Commits all changes tracked by the repositories in the current scope as one transaction.</summary>
public interface IUnitOfWork
{
    /// <exception cref="UniqueConstraintViolationException">A unique index rejected the change.</exception>
    /// <exception cref="ConcurrencyConflictException">The data was changed or deleted since it was loaded.</exception>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
