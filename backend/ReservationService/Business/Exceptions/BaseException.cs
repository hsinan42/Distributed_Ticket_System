namespace ReservationService.Business.Exceptions
{
    // Taban Exception Sınıfı
    public abstract class BaseException : Exception
    {
        protected BaseException(string message) : base(message) { }
    }

    // Spesifik NotFoundException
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
}