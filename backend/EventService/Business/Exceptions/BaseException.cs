namespace EventService.Business.Exceptions
{
    // Taban Exception Sınıfı
    public abstract class BaseException : Exception
    {
        protected BaseException(string message) : base(message) { }
    }

    // Spesifik NotFoundException
    public sealed class NotFoundException : BaseException
    {
        // 1. Dışarıdan özel mesaj geçmek istersen
        public NotFoundException(string message) : base(message) { }

        // 2. Hazır mesaj üreten pratik yardımcı metotlar
        public static NotFoundException ForEvent(Guid id) 
            => new($"ID değeri {id} olan etkinlik sistemde bulunamadı.");

        public static NotFoundException ForUser(string userId) 
            => new($"'{userId}' kimliğine sahip kullanıcı bulunamadı.");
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