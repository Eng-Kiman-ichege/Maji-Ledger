using System.Net;
using System.Text;
using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Middleware;

public class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IConfiguration? configuration = null)
{
    private static readonly HttpClient AlertClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var response = context.Response;
        response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Instance = context.Request.Path
        };

        switch (exception)
        {
            case NotFoundException ex:
                response.StatusCode = (int)HttpStatusCode.NotFound;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Resource Not Found";
                problemDetails.Detail = ex.Message;
                break;

            case ValidationException ex:
                response.StatusCode = (int)HttpStatusCode.UnprocessableEntity;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Validation Failed";
                problemDetails.Detail = ex.Message;
                problemDetails.Extensions["errors"] = ex.Errors;
                break;

            case ConflictException ex:
                response.StatusCode = (int)HttpStatusCode.Conflict;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Conflict";
                problemDetails.Detail = ex.Message;
                break;

            case ForbiddenException ex:
                response.StatusCode = (int)HttpStatusCode.Forbidden;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Forbidden";
                problemDetails.Detail = ex.Message;
                break;

            case UnauthorizedAccessException ex:
                response.StatusCode = (int)HttpStatusCode.Unauthorized;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Unauthorized";
                problemDetails.Detail = ex.Message;
                break;

            case ArgumentException ex:
                response.StatusCode = (int)HttpStatusCode.BadRequest;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Invalid Request";
                problemDetails.Detail = ex.Message;
                break;

            case ExternalGatewayException ex:
                logger.LogWarning("External gateway error ({UpstreamStatus}): {Message}", ex.UpstreamStatusCode, ex.Message);
                response.StatusCode = (int)HttpStatusCode.BadGateway;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "External Gateway Error";
                problemDetails.Detail = ex.Message;
                if (!string.IsNullOrWhiteSpace(ex.ErrorCode))
                    problemDetails.Extensions["gatewayErrorCode"] = ex.ErrorCode;
                break;

            default:
                logger.LogError(exception, "Unhandled exception occurred: {Message}", exception.Message);
                _ = DispatchMonitoringAlertAsync(context, exception);
                response.StatusCode = (int)HttpStatusCode.InternalServerError;
                problemDetails.Status = response.StatusCode;
                problemDetails.Title = "Internal Server Error";
                problemDetails.Detail = "An unexpected error occurred while processing the request.";
                break;
        }

        var json = JsonSerializer.Serialize(problemDetails, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await response.WriteAsync(json);
    }

    private async Task DispatchMonitoringAlertAsync(HttpContext context, Exception exception)
    {
        var webhookUrl = configuration?["Monitoring:AlertWebhookUrl"] ?? Environment.GetEnvironmentVariable("MONITORING_ALERT_WEBHOOK_URL");
        if (string.IsNullOrWhiteSpace(webhookUrl))
            return;

        try
        {
            var serviceName = configuration?["Monitoring:ServiceName"] ?? "MajiLedger-API";
            var text = $"[{serviceName}] 500 error on {context.Request.Method} {context.Request.Path}: {exception.GetType().Name} - {exception.Message}";
            using var content = new StringContent(JsonSerializer.Serialize(new { text, content = text }), Encoding.UTF8, "application/json");
            await AlertClient.PostAsync(webhookUrl.Trim(), content);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not dispatch monitoring webhook alert.");
        }
    }
}
