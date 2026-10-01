namespace ReservationService.Business.Exceptions
{
    public abstract class BaseException : Exception
    {
        protected BaseException(string message, Exception? innerException = null) : base(message, innerException) { }
    }

    public sealed class NotFoundException : BaseException
    {
        public NotFoundException(string message) : base(message) { }
    }
    public sealed class ConflictException : BaseException
    {
        public ConflictException(string message) : base(message) { }
    }

    public sealed class BusinessValidationException : BaseException
    {
        public BusinessValidationException(string message) : base(message) { }
    }

    public sealed class ExternalServiceUnavailableException : BaseException
    {
        public ExternalServiceUnavailableException(
            string message,
            Exception? innerException = null
        ) : base(message, innerException) { }
    }
}