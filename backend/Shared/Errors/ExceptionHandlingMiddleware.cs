using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ticketing.Shared.Errors;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client went away; there is nobody to answer.
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            // The same id the logs and Jaeger use, so an error report can be looked up.
            var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
            var duplicate = IsUniqueViolation(exception);

            var (statusCode, title) = exception switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, "Kaynak bulunamadı"),
                ConflictException => (StatusCodes.Status409Conflict, "İşlem çakışması"),
                DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "İşlem çakışması"),
                _ when duplicate => (StatusCodes.Status409Conflict, "İşlem çakışması"),
                BusinessValidationException => (StatusCodes.Status422UnprocessableEntity, "İş kuralı sağlanmadı"),
                UnauthorizedException => (StatusCodes.Status401Unauthorized, "Oturum gerekli"),
                ForbiddenException => (StatusCodes.Status403Forbidden, "Yetki yok"),
                ExternalServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Servise ulaşılamadı"),
                _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası")
            };

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Beklenmeyen hata. TraceId: {TraceId}", traceId);
            }
            else if (duplicate)
            {
                // Expected when two requests race, but worth seeing if it happens otherwise.
                logger.LogWarning(
                    "Benzersizlik kuralı ihlali. TraceId: {TraceId}. {Error}",
                    traceId, exception.InnerException?.Message);
            }

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = exception switch
                {
                    DbUpdateConcurrencyException => "Kayıt başka bir işlem tarafından değiştirildi.",
                    BaseException => exception.Message,
                    _ when duplicate => "Aynı kayıt zaten var.",
                    _ => "Beklenmeyen bir hata oluştu."
                },
                Instance = context.Request.Path.Value
            };

            problem.Extensions["traceId"] = traceId;

            if (exception is BaseException known)
            {
                foreach (var (key, value) in known.Extensions)
                    problem.Extensions[key] = value;
            }

            await Results.Problem(problem).ExecuteAsync(context);
        }
    }

    private static bool IsUniqueViolation(Exception exception)
        => exception is DbUpdateException
        {
            InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
        };
}
