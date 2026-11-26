namespace Ticketing.Shared.Errors;

public abstract class BaseException : Exception
{
    protected BaseException(string message, Exception? innerException = null)
        : base(message, innerException) { }

    /// <summary>Extra machine readable fields added to the problem details response.</summary>
    public IDictionary<string, object?> Extensions { get; } = new Dictionary<string, object?>();
}

public sealed class NotFoundException(string message) : BaseException(message);

public sealed class ConflictException(string message) : BaseException(message);

public sealed class BusinessValidationException(string message) : BaseException(message);

public sealed class UnauthorizedException(string message) : BaseException(message);

public sealed class ForbiddenException(string message) : BaseException(message);

public sealed class ExternalServiceUnavailableException(string message, Exception? innerException = null)
    : BaseException(message, innerException);
