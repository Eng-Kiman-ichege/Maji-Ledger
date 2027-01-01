using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MajiLedger.Infrastructure.DependencyInjection;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// Registers Infrastructure services: EF Core (SQL Server or PostgreSQL), repositories, and external clients.
    /// The connection string is read from configuration — not hard-coded here.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var rawConnectionString = configuration.GetConnectionString("PropertyLedgerDb")
            ?? configuration.GetConnectionString("MajiLedgerDb")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? configuration["DATABASE_URL"]
            ?? throw new InvalidOperationException(
                "Database connection string ('PropertyLedgerDb', 'MajiLedgerDb', or 'DATABASE_URL') is not configured. " +
                "Add it to appsettings.json or environment variables.");

        if (IsPostgresConfiguration(rawConnectionString, configuration["Database:Provider"]))
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
            var npgsqlConnStr = NormalizePostgresConnectionString(rawConnectionString);
            services.AddDbContext<MajiLedgerDbContext>(options =>
                options.UseNpgsql(npgsqlConnStr, npgsqlOptions =>
                {
                    npgsqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(15),
                        errorCodesToAdd: null);
                }));
        }
        else
        {
            services.AddDbContext<MajiLedgerDbContext>(options =>
                options.UseSqlServer(rawConnectionString, sqlOptions =>
                {
                    sqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorNumbersToAdd: null);
                }));
        }

        services.AddScoped<IApplicationDbContext>(sp =>
            sp.GetRequiredService<MajiLedgerDbContext>());

        // Infrastructure & external services
        services.AddSingleton<IPasswordHasher, Security.PasswordHasher>();
        services.AddSingleton<IJwtTokenService, Security.JwtTokenService>();
        services.AddSingleton<IDateTime, Services.DateTimeService>();
        services.AddScoped<ICurrentUserService, Services.CurrentUserService>();
        services.AddScoped<IIdentityVerificationProvider>(sp => new Security.KenyaIdentityVerificationService(
            configuration,
            sp.GetRequiredService<ILogger<Security.KenyaIdentityVerificationService>>(),
            new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));

        static SocketsHttpHandler CreateResilientHttpHandler() => new()
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
            ConnectTimeout = TimeSpan.FromSeconds(5)
        };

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
            var stsHttp = new HttpClient(CreateResilientHttpHandler())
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
            var darajaHttp = new HttpClient(CreateResilientHttpHandler())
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
            var smsHttp = new HttpClient(CreateResilientHttpHandler())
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
        services.AddSingleton<IExternalAuthVerifier>(sp => new Security.ExternalAuthVerifier(
            new HttpClient { Timeout = TimeSpan.FromSeconds(15) },
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<Security.ExternalAuthVerifier>>()));

        return services;
    }

    /// <summary>
    /// Detects whether the active database connection targets PostgreSQL (Neon / Fly Postgres / RDS)
    /// vs SQL Server (Local / Azure SQL).
    /// </summary>
    public static bool IsPostgresConfiguration(string connectionString, string? explicitProvider = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitProvider))
        {
            if (explicitProvider.Contains("Postgres", StringComparison.OrdinalIgnoreCase) ||
                explicitProvider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (explicitProvider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        var trimmed = connectionString.Trim();
        return trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            || (trimmed.Contains("Host=", StringComparison.OrdinalIgnoreCase)
                && !trimmed.Contains("Server=", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Converts <c>postgres://</c> or <c>postgresql://</c> URIs (e.g. Neon / Fly Postgres)
    /// into standard Npgsql key-value connection strings.
    /// </summary>
    public static string NormalizePostgresConnectionString(string connectionString)
    {
        var trimmed = connectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty,
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            SslMode = SslMode.Require
        };

        var query = uri.Query.TrimStart('?');
        if (!string.IsNullOrEmpty(query))
        {
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                if (kv.Length != 2) continue;
                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var val = Uri.UnescapeDataString(kv[1]);
                if (key == "sslmode" && Enum.TryParse<SslMode>(val.Replace("-", ""), ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
            }
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Initializes the database schema on startup when using a relational provider:
    /// runs EF Core migrations on SQL Server (Azure SQL / local Docker) and
    /// EnsureCreated on PostgreSQL (Neon / Fly Postgres).
    /// </summary>
    public static async Task<bool> InitializeMajiLedgerDatabaseAsync(
        this IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken ct = default)
    {
        var autoInitSetting = configuration["Database:AutoInitialize"];
        if (bool.TryParse(autoInitSetting, out var autoInitialize) && !autoInitialize)
        {
            return true;
        }

        var darajaEnabled = bool.TryParse(configuration["MpesaDaraja:Enabled"], out var dEnabled) && dEnabled;
        var liveShortCode = (configuration["MpesaDaraja:BusinessShortCode"] ?? configuration["MpesaDaraja:C2BShortCode"])?.Trim();
        var expectedMarker = $"Phase3_20261231_v3_{(darajaEnabled && !string.IsNullOrWhiteSpace(liveShortCode) ? liveShortCode : "default")}";

        var rawConnStr = configuration.GetConnectionString("PropertyLedgerDb")
            ?? configuration.GetConnectionString("MajiLedgerDb")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? configuration["DATABASE_URL"];

        if (!string.IsNullOrWhiteSpace(rawConnStr) && IsPostgresConfiguration(rawConnStr, configuration["Database:Provider"]))
        {
            try
            {
                await using var conn = new NpgsqlConnection(NormalizePostgresConnectionString(rawConnStr));
                await conn.OpenAsync(ct);
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    SELECT
                      COALESCE((SELECT "Value" FROM "SystemSettings" WHERE "Key" = 'SchemaSyncMarker' LIMIT 1), '') AS marker,
                      EXISTS(SELECT 1 FROM "ApplicationUsers" WHERE "Role" = 'Admin') AS has_admin
                    """;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (await reader.ReadAsync(ct))
                {
                    var marker = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                    var hasAdmin = !reader.IsDBNull(1) && reader.GetBoolean(1);
                    if (marker == expectedMarker && hasAdmin)
                    {
                        logger.LogInformation("Fast startup: PostgreSQL schema marker ({Marker}) verified.", marker);
                        return true;
                    }
                }
            }
            catch
            {
                // Fresh DB or missing table; fall through to full initialization below
            }
        }

        var db = services.GetRequiredService<MajiLedgerDbContext>();
        if (!db.Database.IsRelational())
        {
            return false;
        }

        if (db.Database.IsNpgsql())
        {
            logger.LogInformation("Ensuring PostgreSQL database schema is initialized and Phase 1/2/3 tables are synchronized.");
            await db.Database.EnsureCreatedAsync(ct);
            await Persistence.PostgresSchemaSynchronizer.EnsurePhase1SchemaAsync(db, ct);
            await Persistence.PostgresSchemaSynchronizer.EnsurePhase2SchemaAsync(db, ct);
            await Persistence.PostgresSchemaSynchronizer.EnsurePhase3SchemaAsync(db, ct);
        }
        else if (db.Database.IsSqlServer())
        {
            logger.LogInformation("Applying pending SQL Server EF Core migrations.");
            await db.Database.MigrateAsync(ct);
        }

        // Sync configured live M-Pesa PayBill shortcode into PaymentProviderConfigs & SpaceKcPaybillShortCode
        if (darajaEnabled && !string.IsNullOrWhiteSpace(liveShortCode))
        {
            var isProd = string.Equals(configuration["MpesaDaraja:Environment"], "Production", StringComparison.OrdinalIgnoreCase);
            var envType = isProd ? Domain.Enums.EnvironmentType.Production : Domain.Enums.EnvironmentType.Sandbox;

            var existingCfg = await db.PaymentProviderConfigs
                .FirstOrDefaultAsync(p => p.PropertyId == null && p.BusinessShortCode == liveShortCode && p.IsActive, ct);

            if (existingCfg == null)
            {
                db.PaymentProviderConfigs.Add(Domain.Entities.PaymentProviderConfig.Create(
                    Domain.Enums.PaymentProviderType.MpesaPaybill,
                    liveShortCode,
                    $"SpaceKC M-Pesa PayBill {liveShortCode}",
                    envType,
                    null,
                    "StartupSync"));
            }

            var paybillSetting = await db.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "SpaceKcPaybillShortCode", ct);
            if (paybillSetting == null)
            {
                db.SystemSettings.Add(Domain.Entities.SystemSetting.Create(
                    "SpaceKcPaybillShortCode",
                    liveShortCode,
                    Domain.Enums.SettingCategory.Financial,
                    "Authoritative M-Pesa PayBill shortcode synced from MpesaDaraja configuration.",
                    false,
                    "StartupSync"));
            }
            else if (paybillSetting.Value is "522533" or "174379" or "000000" || paybillSetting.Value != liveShortCode)
            {
                paybillSetting.Update(liveShortCode, "StartupSync");
            }

            var staleSettings = await db.PropertyPaymentSettings
                .Where(s => s.SpaceKcPaybillNumber == "522533" || s.SpaceKcPaybillNumber == "174379" || s.SpaceKcPaybillNumber == "000000")
                .ToListAsync(ct);
            foreach (var stale in staleSettings)
            {
                stale.SyncSpaceKcPaybill(liveShortCode, "StartupSync");
            }

            await db.SaveChangesAsync(ct);
        }

        if (db.Database.IsNpgsql())
        {
            var markerSetting = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == "SchemaSyncMarker", ct);
            if (markerSetting == null)
            {
                db.SystemSettings.Add(Domain.Entities.SystemSetting.Create(
                    "SchemaSyncMarker",
                    expectedMarker,
                    Domain.Enums.SettingCategory.General,
                    "PostgreSQL DDL synchronization fast-boot marker.",
                    false,
                    "StartupSync"));
            }
            else if (markerSetting.Value != expectedMarker)
            {
                markerSetting.Update(expectedMarker, "StartupSync");
            }

            await db.SaveChangesAsync(ct);
        }

        return false;
    }
}
