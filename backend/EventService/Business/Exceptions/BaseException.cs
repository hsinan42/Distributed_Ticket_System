namespace EventService.Business.Exceptions
{
    public abstract class BaseException : Exception
    {
        protected BaseException(string message) : base(message) { }
    }

    public sealed class NotFoundException : BaseException
    {
        public NotFoundException(string message) : base(message) { }

        public static NotFoundException ForEvent(Guid id) 
            => new($"Event with ID {id} not found.");

        public static NotFoundException ForUser(string userId) 
            => new($"User with ID '{userId}' not found.");
    }
    public sealed class ConflictException : BaseException
    {
        public ConflictException(string message) : base(message) { }
    }

    public sealed class BusinessValidationException : BaseException
    {
        public BusinessValidationException(string message) : base(message) { }
    }
}