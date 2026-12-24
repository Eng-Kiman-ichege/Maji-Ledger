using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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

        // ── 1. STS Vending Water API ──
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

        services.AddSingleton(Options.Create(stsOptions));
        if (stsEnabled && !string.IsNullOrWhiteSpace(stsBaseUrl))
        {
            var stsHttp = new HttpClient
            {
                BaseAddress = new Uri(stsBaseUrl.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(Math.Max(5, stsOptions.TimeoutSeconds))
            };
            services.AddScoped(sp => new Services.HttpStsTokenService(
                stsHttp,
                sp.GetRequiredService<IOptions<Services.StsVendingOptions>>(),
                sp.GetRequiredService<ILogger<Services.HttpStsTokenService>>()));
            services.AddScoped<IStsTokenService>(sp => sp.GetRequiredService<Services.HttpStsTokenService>());
            services.AddScoped<IStsManagementService>(sp => sp.GetRequiredService<Services.HttpStsTokenService>());
        }
        else
        {
            services.AddScoped<IStsTokenService, Services.PlaceholderStsTokenService>();
        }

        // ── 2. M-Pesa Daraja Gateway (STK Push & C2B) ──
        var darajaSection = configuration.GetSection(Services.DarajaOptions.SectionName);
        var darajaEnabled = bool.TryParse(darajaSection["Enabled"], out var dEnabled) && dEnabled;
        var darajaOptions = new Services.DarajaOptions
        {
            Enabled = darajaEnabled,
            Environment = darajaSection["Environment"] ?? "Sandbox",
            BaseUrl = darajaSection["BaseUrl"] ?? string.Empty,
            ConsumerKey = darajaSection["ConsumerKey"] ?? string.Empty,
            ConsumerSecret = darajaSection["ConsumerSecret"] ?? string.Empty,
            BusinessShortCode = darajaSection["BusinessShortCode"] ?? string.Empty,
            Passkey = darajaSection["Passkey"] ?? string.Empty,
            TransactionType = darajaSection["TransactionType"] ?? "CustomerPayBillOnline",
            CallbackUrl = darajaSection["CallbackUrl"] ?? string.Empty,
            AccountReferencePrefix = darajaSection["AccountReferencePrefix"] ?? string.Empty,
            C2BShortCode = darajaSection["C2BShortCode"] ?? string.Empty,
            C2BValidationUrl = darajaSection["C2BValidationUrl"] ?? string.Empty,
            C2BConfirmationUrl = darajaSection["C2BConfirmationUrl"] ?? string.Empty,
            C2BResponseType = darajaSection["C2BResponseType"] ?? "Completed",
            TimeoutSeconds = int.TryParse(darajaSection["TimeoutSeconds"], out var dt) ? dt : 30
        };

        services.AddSingleton(Options.Create(darajaOptions));
        if (darajaEnabled)
        {
            var darajaHttp = new HttpClient
            {
                BaseAddress = new Uri(darajaOptions.ResolveBaseUrl() + "/"),
                Timeout = TimeSpan.FromSeconds(Math.Max(5, darajaOptions.TimeoutSeconds))
            };
            services.AddSingleton(sp => new Services.DarajaPaymentGatewayService(
                darajaHttp,
                sp.GetRequiredService<IOptions<Services.DarajaOptions>>(),
                sp.GetRequiredService<ILogger<Services.DarajaPaymentGatewayService>>()));
            services.AddScoped<IPaymentGatewayService>(sp => sp.GetRequiredService<Services.DarajaPaymentGatewayService>());
            services.AddScoped<IDarajaManagementService>(sp => sp.GetRequiredService<Services.DarajaPaymentGatewayService>());
        }
        else
        {
            services.AddScoped<IPaymentGatewayService, Services.PlaceholderPaymentGatewayService>();
        }

        // ── 3. SMS Gateway (Advanta Africa / Africa's Talking) ──
        var smsSection = configuration.GetSection(Services.SmsGatewayOptions.SectionName);
        var smsEnabled = bool.TryParse(smsSection["Enabled"], out var sEnabled) && sEnabled;
        var smsOptions = new Services.SmsGatewayOptions
        {
            Enabled = smsEnabled,
            Provider = smsSection["Provider"] ?? "AfricasTalking",
            Environment = smsSection["Environment"] ?? "Sandbox",
            BaseUrl = smsSection["BaseUrl"] ?? string.Empty,
            PartnerId = smsSection["PartnerId"] ?? string.Empty,
            Username = smsSection["Username"] ?? "sandbox",
            ApiKey = smsSection["ApiKey"] ?? string.Empty,
            SenderId = smsSection["SenderId"] ?? string.Empty,
            FallbackSenderId = smsSection["FallbackSenderId"] ?? string.Empty,
            TimeoutSeconds = int.TryParse(smsSection["TimeoutSeconds"], out var st) ? st : 20
        };

        services.AddSingleton(Options.Create(smsOptions));
        if (smsEnabled)
        {
            var smsHttp = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(Math.Max(5, smsOptions.TimeoutSeconds))
            };
            if (smsOptions.Provider.Contains("Advanta", StringComparison.OrdinalIgnoreCase))
            {
                services.AddSingleton(sp => new Services.AdvantaAfricaSmsGatewayService(
                    smsHttp,
                    sp.GetRequiredService<IOptions<Services.SmsGatewayOptions>>(),
                    sp.GetRequiredService<ILogger<Services.AdvantaAfricaSmsGatewayService>>(),
                    sp.GetService<IServiceScopeFactory>()));
                services.AddScoped<ISmsGatewayService>(sp => sp.GetRequiredService<Services.AdvantaAfricaSmsGatewayService>());
                services.AddScoped<ISmsGatewayAdminService>(sp => sp.GetRequiredService<Services.AdvantaAfricaSmsGatewayService>());
            }
            else
            {
                services.AddSingleton(sp => new Services.AfricasTalkingSmsGatewayService(
                    smsHttp,
                    sp.GetRequiredService<IOptions<Services.SmsGatewayOptions>>(),
                    sp.GetRequiredService<ILogger<Services.AfricasTalkingSmsGatewayService>>(),
                    sp.GetService<IServiceScopeFactory>()));
                services.AddScoped<ISmsGatewayService>(sp => sp.GetRequiredService<Services.AfricasTalkingSmsGatewayService>());
                services.AddScoped<ISmsGatewayAdminService>(sp => sp.GetRequiredService<Services.AfricasTalkingSmsGatewayService>());
            }
        }
        else
        {
            services.AddScoped<ISmsGatewayService, Services.PlaceholderSmsGatewayService>();
        }

        services.AddSingleton<IQrCodeGeneratorService, Services.QrCodeGeneratorService>();

        return services;
    }
}
