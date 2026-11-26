namespace EventService.Api.Models
{
    /// <summary>Response envelope of the catalog API: { isSuccess, message, data }.</summary>
    public class ApiResult
    {
        public bool IsSuccess { get; init; }
        public string? Message { get; init; }

        public static ApiResult Success(string? message = null)
            => new() { IsSuccess = true, Message = message };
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
    }

    public sealed record CreatedDto(Guid Id);
}
