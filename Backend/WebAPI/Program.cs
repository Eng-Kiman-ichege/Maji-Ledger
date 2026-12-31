using System.IdentityModel.Tokens.Jwt;
using System.Text;
using MajiLedger.Application;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Infrastructure.DependencyInjection;
using MajiLedger.WebAPI.Authorization;
using MajiLedger.WebAPI.Middleware;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Honor cloud platform PORT env var (Fly.io / Render) when ASPNETCORE_URLS isn't explicitly set
var platformPort = Environment.GetEnvironmentVariable("PORT");
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    if (!string.IsNullOrWhiteSpace(platformPort))
        builder.WebHost.UseUrls($"http://0.0.0.0:{platformPort}");
    else if (!builder.Environment.IsDevelopment())
        builder.WebHost.UseUrls("http://0.0.0.0:8080");
}

// ────────────────────────────────────────────
// 1.  Application (MediatR, validators)
// ────────────────────────────────────────────
builder.Services.AddApplication();

// ────────────────────────────────────────────
// 2.  Infrastructure (EF Core, repositories)
// ────────────────────────────────────────────
builder.Services.AddInfrastructure(builder.Configuration);

// Override Infrastructure's placeholder CurrentUserService with the
// HTTP-context-aware one that reads claims from the JWT token.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<MajiLedger.Application.Common.Interfaces.ICurrentUserService,
    MajiLedger.WebAPI.Services.CurrentUserService>();

builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(25);
});
builder.Services.AddSingleton<MajiLedger.WebAPI.Services.PaymentWebhookBackgroundService>();
builder.Services.AddSingleton<MajiLedger.WebAPI.Services.IPaymentWebhookQueue>(sp =>
    sp.GetRequiredService<MajiLedger.WebAPI.Services.PaymentWebhookBackgroundService>());
builder.Services.AddHostedService(sp =>
    sp.GetRequiredService<MajiLedger.WebAPI.Services.PaymentWebhookBackgroundService>());
builder.Services.AddHostedService<MajiLedger.WebAPI.Services.StartupWarmupHostedService>();

// ────────────────────────────────────────────
// 3.  Authentication & JWT
// ────────────────────────────────────────────
var secret = builder.Configuration["Jwt:Secret"] 
             ?? builder.Configuration["JwtSettings:Secret"]
             ?? "PropertyLedger_DefaultSecureDevelopmentSecretKey_MustBeAtLeast32BytesLong!";
var issuer = builder.Configuration["Jwt:Issuer"] ?? builder.Configuration["JwtSettings:Issuer"] ?? "PropertyLedger";
var audience = builder.Configuration["Jwt:Audience"] ?? builder.Configuration["JwtSettings:Audience"] ?? "PropertyLedgerClients";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async ctx =>
        {
            var jti = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (string.IsNullOrWhiteSpace(jti)) return;

            var db = ctx.HttpContext.RequestServices.GetService<IApplicationDbContext>();
            if (db == null) return;

            var session = await db.UserSessionRecords.FirstOrDefaultAsync(s => s.TokenJti == jti, ctx.HttpContext.RequestAborted);
            if (session == null) return;

            if (session.IsRevoked)
            {
                ctx.Fail("This device session has been signed out.");
                return;
            }

            var secSetting = await db.UserSecuritySettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == session.UserId, ctx.HttpContext.RequestAborted);
            var idleMins = secSetting?.IdleTimeoutMinutes ?? 15;
            var now = DateTime.UtcNow;

            if (now - session.LastSeenAtUtc > TimeSpan.FromMinutes(Math.Max(5, idleMins)))
            {
                session.Revoke($"Idle timeout after {idleMins} minutes of inactivity", "System");
                await db.SaveChangesAsync(ctx.HttpContext.RequestAborted);
                ctx.Fail("Session expired due to inactivity.");
                return;
            }

            if (now - session.LastSeenAtUtc > TimeSpan.FromMinutes(2))
            {
                session.Touch(now);
                await db.SaveChangesAsync(ctx.HttpContext.RequestAborted);
            }
        }
    };
});

// ────────────────────────────────────────────
// 4.  Authorization & Policies
// ────────────────────────────────────────────
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, ModuleAccessAuthorizationHandler>();

builder.Services.AddAuthorization(options =>
{
    // Policies for Modules
    options.AddPolicy($"Module:{AppModules.PropertyManagement}", policy =>
        policy.Requirements.Add(new ModuleAccessRequirement(AppModules.PropertyManagement)));

    options.AddPolicy($"Module:{AppModules.WaterLedger}", policy =>
        policy.Requirements.Add(new ModuleAccessRequirement(AppModules.WaterLedger)));

    options.AddPolicy($"Module:{AppModules.PlatformAdmin}", policy =>
        policy.Requirements.Add(new ModuleAccessRequirement(AppModules.PlatformAdmin)));

    options.AddPolicy($"Module:{AppModules.SalesPipeline}", policy =>
        policy.Requirements.Add(new ModuleAccessRequirement(AppModules.SalesPipeline)));

    // Policies for Roles
    options.AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
    options.AddPolicy("RequireLandlord", policy => policy.RequireRole("Admin", "Owner"));
    options.AddPolicy("RequireSales", policy => policy.RequireRole("Admin", "SalesLead", "SalesAgent", "FieldAgent"));
});

// ────────────────────────────────────────────
// 5.  API layer
// ────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();

// ────────────────────────────────────────────
// 6.  Swagger / OpenAPI with JWT Bearer
// ────────────────────────────────────────────
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "PropertyLedger API",
        Version     = "v1",
        Description = "Unified Property Management and Water Ledger Platform API.",
        Contact     = new OpenApiContact { Name = "PropertyLedger" }
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token: Bearer {your token}"
    });

    options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer"),
            new List<string>()
        }
    });
});

// ────────────────────────────────────────────
// 6.  Health checks
// ────────────────────────────────────────────
builder.Services.AddHealthChecks();

// ────────────────────────────────────────────
// 7.  CORS & Reverse-Proxy Headers
// ────────────────────────────────────────────
var configuredOrigins = new List<string>();
var originSection = builder.Configuration.GetSection("Cors:AllowedOrigins");
foreach (var child in originSection.GetChildren())
{
    if (!string.IsNullOrWhiteSpace(child.Value))
        configuredOrigins.Add(child.Value.Trim().TrimEnd('/'));
}
var flatCors = builder.Configuration["Cors:AllowedOrigins"]
    ?? Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
if (!string.IsNullOrWhiteSpace(flatCors))
{
    foreach (var origin in flatCors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        configuredOrigins.Add(origin.TrimEnd('/'));
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (configuredOrigins.Count > 0)
        {
            policy.WithOrigins(configuredOrigins.ToArray())
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            policy.SetIsOriginAllowed(_ => true)
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

// ════════════════════════════════════════════
var app = builder.Build();
// ════════════════════════════════════════════

// ────────────────────────────────────────────
// 8.  Middleware pipeline
// ────────────────────────────────────────────
app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Maji Ledger API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("AllowFrontend");
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// ────────────────────────────────────────────
// 9.  Health-check endpoint
// ────────────────────────────────────────────
app.MapHealthChecks("/health");

app.MapGet("/", () => app.Environment.IsDevelopment()
    ? Results.Redirect("/swagger")
    : Results.Ok(new { service = "MajiLedger API", status = "running", health = "/health" }))
    .ExcludeFromDescription();

// ────────────────────────────────────────────
// 10. Initialize DB & Seed Default Admin if none exists
// ────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var fastReady = await scope.ServiceProvider.InitializeMajiLedgerDatabaseAsync(builder.Configuration, logger);

        if (!fastReady)
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new MajiLedger.Application.Features.Auth.SeedDefaultAdminCommand());
        }

        if (builder.Configuration.GetValue<bool>("SeedDemoData", defaultValue: false))
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new MajiLedger.Application.Features.Auth.SeedDemoDataCommand());
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not initialize/seed database on startup: {Message}", ex.Message);
    }
}

app.Run();
