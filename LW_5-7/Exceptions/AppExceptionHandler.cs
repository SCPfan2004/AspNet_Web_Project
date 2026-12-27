
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LW_5_7.Exceptions;

public class AppExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(IProblemDetailsService p, ILogger<AppExceptionHandler> l)
    {
        _problemDetailsService = p;
        _logger = l;
    }
    
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Запис не знайдено"),
            ConflictException => (StatusCodes.Status409Conflict, "Конфлікт із станом даних"),
            BusinessRuleException => (StatusCodes.Status422UnprocessableEntity, "Порушено правило предметної області"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Доступ до ресурсу заборонено."),
            _ => (StatusCodes.Status500InternalServerError, "Внутрішня помилка сервера")
        };

        if(status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Необроблений виняток під час {Method}, {Path}", context.Request.Method, context.Request.Path);
        }
        else
        {
            _logger.LogWarning("{Status}: {Message}", status, exception.Message);
        }

        context.Response.StatusCode = status;
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Title = title,
                Status = status,
                Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message
            }
        });
    }
}