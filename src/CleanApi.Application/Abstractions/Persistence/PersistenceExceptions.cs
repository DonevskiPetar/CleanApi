namespace CleanApi.Application.Abstractions.Persistence;

// Persistence failures that a command handler can turn into an expected Result (409 Conflict).
// Infrastructure translates provider-specific exceptions into these, so handlers stay free of EF Core and SQL Server.

/// <summary>A unique index rejected the change, e.g. two requests created the same name at the same time.</summary>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException()
        : base("A unique constraint was violated.")
    {
    }

    public UniqueConstraintViolationException(string message)
        : base(message)
    {
    }

    public UniqueConstraintViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The data was changed or deleted by someone else after it was loaded (optimistic concurrency).</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The data was changed by someone else after it was loaded.")
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
