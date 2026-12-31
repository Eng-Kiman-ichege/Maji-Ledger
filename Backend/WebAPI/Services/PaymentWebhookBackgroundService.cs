using System.Diagnostics;
using System.Threading.Channels;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.WebAPI.Services;

public sealed record QueuedC2BWebhook(
    string ShortCode,
    string BillRefNumber,
    string TransId,
    decimal Amount,
    string RawMsisdn,
    DateTime PaidAtUtc,
    string? PayerName);

public interface IPaymentWebhookQueue
{
    ValueTask EnqueueC2BAsync(QueuedC2BWebhook webhook);
}

public sealed class PaymentWebhookBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<PaymentWebhookBackgroundService> logger) : BackgroundService, IPaymentWebhookQueue
{
    private readonly Channel<QueuedC2BWebhook> _channel = Channel.CreateUnbounded<QueuedC2BWebhook>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ValueTask EnqueueC2BAsync(QueuedC2BWebhook webhook)
        => _channel.Writer.WriteAsync(webhook);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            await ProcessItemAsync(item);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _channel.Writer.TryComplete();
        while (_channel.Reader.TryRead(out var pending))
        {
            await ProcessItemAsync(pending);
        }
        await base.StopAsync(cancellationToken);
    }

    private async Task ProcessItemAsync(QueuedC2BWebhook item)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();

            var msisdnTrim = (item.RawMsisdn ?? string.Empty).Trim();
            var msisdnKind = msisdnTrim.Length == 64 && msisdnTrim.All(Uri.IsHexDigit)
                ? "sha256"
                : msisdnTrim.Contains('*')
                    ? "masked"
                    : string.IsNullOrWhiteSpace(msisdnTrim)
                        ? "empty"
                        : "plain";

            var resolvedPhone = await C2BPhoneResolver.ResolveRecipientPhoneAsync(
                db, item.RawMsisdn, item.BillRefNumber, cts.Token);

            var result = await sender.Send(new ProcessC2BPaybillPaymentCommand(
                BusinessShortCode: item.ShortCode,
                BillRefNumber: item.BillRefNumber,
                ProviderRef: item.TransId,
                Amount: item.Amount,
                CustomerPhone: resolvedPhone,
                PaidAt: item.PaidAtUtc,
                PayerName: item.PayerName,
                Channel: PaymentChannel.MpesaPaybill), cts.Token);

            sw.Stop();
            logger.LogInformation(
                "Daraja C2B worker completed: TransID={TransID}, MsisdnKind={MsisdnKind}, HasPhone={HasPhone}, MatchedKind={Kind}, Ref={Ref}, TokenIssued={HasToken}, Units={Units}, ElapsedMs={ElapsedMs}",
                item.TransId, msisdnKind, !string.IsNullOrWhiteSpace(resolvedPhone),
                result.MatchedKind, result.Reference, !string.IsNullOrWhiteSpace(result.WaterToken),
                result.UnitsIssued, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(ex,
                "Daraja C2B worker failed for TransID={TransID}, BillRef={BillRef} after {ElapsedMs}ms.",
                item.TransId, item.BillRefNumber, sw.ElapsedMilliseconds);
        }
    }
}

/// <summary>
/// Pre-warms EF Core compiled queries, DB connections, and Daraja OAuth tokens right after HTTP server startup
/// so the first C2B/QR request avoids cold JIT and OAuth round-trip penalties.
/// </summary>
public sealed class StartupWarmupHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<StartupWarmupHostedService> logger,
    IDarajaManagementService? darajaManagement = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

            _ = await db.Meters.AsNoTracking()
                .Where(m => !m.IsDeleted)
                .OrderBy(m => m.Id)
                .Select(m => m.Id)
                .Take(1)
                .FirstOrDefaultAsync(stoppingToken);

            _ = await db.SystemSettings.AsNoTracking()
                .Where(s => s.Key == "SpaceKcPaybillShortCode" || s.Key == "SmsGateway:SenderId")
                .OrderBy(s => s.Id)
                .Select(s => s.Value)
                .FirstOrDefaultAsync(stoppingToken);

            if (darajaManagement != null)
            {
                try
                {
                    await darajaManagement.WarmUpAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Startup Daraja OAuth warmup skipped: {Message}", ex.Message);
                }
            }

            sw.Stop();
            logger.LogInformation("Startup warmup completed in {ElapsedMs}ms.", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Startup warmup aborted: {Message}", ex.Message);
        }
    }
}
