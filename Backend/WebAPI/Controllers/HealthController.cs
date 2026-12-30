using MajiLedger.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.WebAPI.Controllers;

/// <summary>
/// Health &amp; readiness endpoints for uptime monitors (Fly.io, Vercel, Better Stack).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class HealthController(
    MajiLedgerDbContext? db = null,
    IWebHostEnvironment? env = null) : ControllerBase
{
    /// <summary>Returns a simple liveness response confirming the API is running.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "healthy",
            service = "MajiLedger API",
            environment = env?.EnvironmentName ?? "Unknown",
            version = "1.1.0",
            utc = DateTime.UtcNow
        });
    }

    /// <summary>Readiness check verifying live database connectivity for uptime alerts.</summary>
    [HttpGet("ready")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Ready(CancellationToken ct)
    {
        if (db == null)
        {
            return Ok(new { status = "ready", database = "skipped", utc = DateTime.UtcNow });
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var canConnect = await db.Database.CanConnectAsync(ct);
        sw.Stop();

        if (!canConnect)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                status = "degraded",
                database = "unreachable",
                latencyMs = sw.ElapsedMilliseconds,
                utc = DateTime.UtcNow
            });
        }

        return Ok(new
        {
            status = "ready",
            database = db.Database.IsNpgsql() ? "postgres" : "sqlserver",
            environment = env?.EnvironmentName ?? "Unknown",
            latencyMs = sw.ElapsedMilliseconds,
            utc = DateTime.UtcNow
        });
    }
}
