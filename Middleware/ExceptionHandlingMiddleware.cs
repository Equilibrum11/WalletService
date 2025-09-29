using System.Net;
using System.Text.Json;
using WalletService.Models;
using WalletService.Exceptions;

namespace WalletService.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger = logger;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled exception occurred during request {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, exception, _logger);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception, ILogger logger)
    {
        context.Response.ContentType = "application/json";

        var apiResponse = exception switch
        {
            WalletNotFoundException => ApiResponse.Error(
                exception.Message,
                (int)HttpStatusCode.NotFound),
            InsufficientBalanceException => ApiResponse.Error(
                exception.Message,
                (int)HttpStatusCode.BadRequest),
            InvalidTransactionAmountException => ApiResponse.Error(
                exception.Message,
                (int)HttpStatusCode.BadRequest),
            LockAcquisitionException => ApiResponse.Error(
                exception.Message,
                (int)HttpStatusCode.Conflict),
            ArgumentException => ApiResponse.Error(
                exception.Message,
                (int)HttpStatusCode.BadRequest),
            _ => ApiResponse.Error(
                "An internal server error occurred",
                (int)HttpStatusCode.InternalServerError,
                exception.Message)
        };

        context.Response.StatusCode = apiResponse.StatusCode;

        logger.LogWarning("Exception handled: {ExceptionType} - Status: {StatusCode} - Message: {Message}",
            exception.GetType().Name,
            apiResponse.StatusCode,
            exception.Message);

        var jsonResponse = JsonSerializer.Serialize(apiResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(jsonResponse);
    }
}