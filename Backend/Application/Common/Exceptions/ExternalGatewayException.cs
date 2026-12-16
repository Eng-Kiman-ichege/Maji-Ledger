namespace MajiLedger.Application.Common.Exceptions;

/// <summary>
/// Thrown when an external gateway (Safaricom Daraja, Africa's Talking, STS) rejects or fails a request.
/// Inherits <see cref="InvalidOperationException"/> for compatibility and maps to HTTP 502 in WebAPI.
/// </summary>
public class ExternalGatewayException(string message, int? upstreamStatusCode = null, string? errorCode = null)
    : InvalidOperationException(message)
{
    public int? UpstreamStatusCode { get; } = upstreamStatusCode;
    public string? ErrorCode { get; } = errorCode;
}
