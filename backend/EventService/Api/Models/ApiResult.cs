namespace EventService.Api.Models
{
    public class ApiResult
    {
        public bool IsSuccess { get; init; }
        public string? Message { get; init; }

        public static ApiResult Success(string? message = null)
            => new() { IsSuccess = true, Message = message };

        public static ApiResult Failure(string message)
            => new() { IsSuccess = false, Message = message };
    }
    
    public class ApiResult<T>
    {
        public bool IsSuccess { get; init; }
        public string? Message { get; init; }
        public T? Data { get; init; }

        public static ApiResult<T> Success(T data, string? message = null)
            => new()
            {
                IsSuccess = true,
                Message = message,
                Data = data
            };
        
        public static ApiResult<T> Failure(string message)
            => new()
            {
                IsSuccess = false,
                Message = message,
            };
    }
}