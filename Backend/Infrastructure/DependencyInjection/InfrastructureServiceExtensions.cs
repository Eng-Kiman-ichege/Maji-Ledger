using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MajiLedger.Infrastructure.DependencyInjection;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// Registers Infrastructure services: EF Core (SQL Server), repositories, and external clients.
    /// The connection string is read from configuration — not hard-coded here.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PropertyLedgerDb")
            ?? configuration.GetConnectionString("MajiLedgerDb")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string ('PropertyLedgerDb' or 'MajiLedgerDb') is not configured. " +
                "Add it to appsettings.json or environment variables.");

        services.AddDbContext<MajiLedgerDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null);
            }));

        services.AddScoped<IApplicationDbContext>(sp =>
            sp.GetRequiredService<MajiLedgerDbContext>());

        // Infrastructure & external services
        services.AddSingleton<IPasswordHasher, Security.PasswordHasher>();
        services.AddSingleton<IJwtTokenService, Security.JwtTokenService>();
        services.AddSingleton<IDateTime, Services.DateTimeService>();
        services.AddScoped<ICurrentUserService, Services.CurrentUserService>();

        var stsSection = configuration.GetSection(Services.StsVendingOptions.SectionName);
        var stsEnabled = bool.TryParse(stsSection["Enabled"], out var enabledVal) && enabledVal;
        var stsBaseUrl = stsSection["BaseUrl"] ?? string.Empty;

        var stsOptions = new Services.StsVendingOptions
        {
            Enabled = stsEnabled,
            BaseUrl = stsBaseUrl,
            UserId = stsSection["UserId"] ?? stsSection["Username"] ?? string.Empty,
            Password = stsSection["Password"] ?? string.Empty,
            MeterType = int.TryParse(stsSection["MeterType"], out var mt) ? mt : 2,
            VendingType = int.TryParse(stsSection["VendingType"], out var vt) ? vt : 1,
            DefaultUseTypeId = stsSection["DefaultUseTypeId"] ?? "RES01",
            TimeoutSeconds = int.TryParse(stsSection["TimeoutSeconds"], out var timeout) ? timeout : 30
        };

        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(stsOptions));
        if (stsEnabled && !string.IsNullOrWhiteSpace(stsBaseUrl))
        {
            services.AddSingleton(_ => new HttpClient
            {
                BaseAddress = new Uri(stsBaseUrl.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(Math.Max(5, stsOptions.TimeoutSeconds))
            });
            services.AddScoped<Services.HttpStsTokenService>();
            services.AddScoped<IStsTokenService>(sp => sp.GetRequiredService<Services.HttpStsTokenService>());
            services.AddScoped<IStsManagementService>(sp => sp.GetRequiredService<Services.HttpStsTokenService>());
        }
        else
        {
            services.AddScoped<IStsTokenService, Services.PlaceholderStsTokenService>();
        }

        services.AddScoped<ISmsGatewayService, Services.PlaceholderSmsGatewayService>();
        services.AddScoped<IPaymentGatewayService, Services.PlaceholderPaymentGatewayService>();
        services.AddSingleton<IQrCodeGeneratorService, Services.QrCodeGeneratorService>();

        return services;
    }
}
