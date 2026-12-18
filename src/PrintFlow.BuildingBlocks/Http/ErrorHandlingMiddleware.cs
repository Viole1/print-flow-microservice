using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PrintFlow.BuildingBlocks.Errors;

namespace PrintFlow.BuildingBlocks.Http;

public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ProblemException ex)
        {
            await WriteProblemAsync(context, ex.StatusCode, ex.Code, ex.Message, ex.Errors);
        }
        catch (DbUpdateConcurrencyException)
        {
            await WriteProblemAsync(
                context, StatusCodes.Status409Conflict, "ORDER_VERSION_CONFLICT",
                "The order was modified by another request. Reload and try again.");
        }
        catch (RequestTimeoutException ex)
        {
            logger.LogError(ex, "Downstream service did not respond while processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context, StatusCodes.Status503ServiceUnavailable, "SERVICE_UNAVAILABLE",
                "A dependent service did not respond in time. Try again later.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR", "An unexpected error occurred.");
        }
    }

    private static async Task WriteProblemAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
            Type = $"https://printflow.local/problems/{code}",
        };
        problem.Extensions["code"] = code;
        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors;
        }

        await context.Response.WriteAsJsonAsync(problem);
    }
}

public static class ErrorHandlingMiddlewareExtensions
{
    public static IApplicationBuilder UsePrintFlowErrorHandling(this IApplicationBuilder app)
        => app.UseMiddleware<ErrorHandlingMiddleware>();
}

