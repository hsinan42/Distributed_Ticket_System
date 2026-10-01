using ReservationService.Business.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace ReservationService.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (statusCode, title) = exception switch
            {
                NotFoundException =>
                    (StatusCodes.Status404NotFound, "Kaynak bulunamadı"),

                ConflictException =>
                    (StatusCodes.Status409Conflict, "İşlem çakışması"),

                BusinessValidationException =>
                    (StatusCodes.Status422UnprocessableEntity, "İş kuralı sağlanmadı"),
                
                ExternalServiceUnavailableException =>
                    (StatusCodes.Status503ServiceUnavailable, "Servise ulaşılamadı"),

                _ =>
                    (StatusCodes.Status500InternalServerError, "Sunucu hatası")
            };

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    exception,
                    "Beklenmeyen hata. TraceId: {TraceId}",
                    context.TraceIdentifier);
            }

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = statusCode == StatusCodes.Status500InternalServerError
                    ? "Beklenmeyen bir hata oluştu."
                    : exception.Message,
                Instance = context.Request.Path.Value
            };

            problem.Extensions["traceId"] = context.TraceIdentifier;

            await Results.Problem(problem).ExecuteAsync(context);
        }
    }
}