using System.Globalization;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.SmsWallet;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record SmsWalletTransactionDto(
    Guid Id,
    SmsWalletTransactionType Type,
    decimal? AmountKes,
    decimal? BalanceAfterKes,
    int MessageCount,
    string Reference,
    string Description,
    string Category,
    string Status,
    string PerformedBy,
    DateTime OccurredAtUtc);

public record SmsWalletOverviewDto(
    Guid WalletId,
    Guid AccountId,
    string AccountName,
    bool CanSeeCosts,
    bool CanTopUp,
    decimal? BalanceKes,
    decimal? UnitCostKes,
    decimal? LowBalanceThresholdKes,
    int MessagesRemaining,
    bool IsLowBalance,
    decimal? TotalTopUpsKes,
    int TotalMessagesSent,
    DateTime? LastTopUpAtUtc,
    List<SmsWalletTransactionDto> Transactions);

public record BulkSmsCostPreviewDto(
    Guid AccountId,
    int RecipientCount,
    int MessagesRemaining,
    bool SufficientBalance,
    int ShortfallMessages,
    bool CanSeeCosts,
    decimal? UnitCostKes,
    decimal? EstimatedCostKes,
    decimal? BalanceKes,
    string StatusMessage);

public record InitiateSmsWalletTopUpResultDto(
    Guid TransactionId,
    string CheckoutRequestId,
    decimal AmountKes,
    int EstimatedSmsAdded,
    string CustomerMessage);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetSmsWalletOverviewQuery(Guid? AccountId = null) : IRequest<SmsWalletOverviewDto?>;

public record PreviewBulkSmsCostQuery(int RecipientCount, Guid? AccountId = null) : IRequest<BulkSmsCostPreviewDto>;

public record InitiateSmsWalletTopUpCommand(
    decimal AmountKes,
    string PhoneNumber,
    Guid? AccountId = null) : IRequest<InitiateSmsWalletTopUpResultDto>;

public record SyncSmsWalletTopUpCommand(string CheckoutRequestId) : IRequest<SmsWalletOverviewDto>;

public record ConfirmSmsWalletTopUpCallbackCommand(
    string CheckoutId,
    string ReceiptRef,
    decimal AmountConfirmed,
    bool Succeeded,
    string? FailureReason = null) : IRequest<bool>;

// ── Shared Helper ─────────────────────────────────────────────────────────────

public static class SmsWalletHelper
{
    public static async Task<Guid?> ResolveAccountIdAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid? accountIdOverride,
        CancellationToken ct)
    {
        if (accountIdOverride.HasValue && await db.Accounts.AsNoTracking().AnyAsync(a => a.Id == accountIdOverride.Value && a.IsActive, ct))
            return accountIdOverride.Value;

        if (Guid.TryParse(currentUser.UserId, out var userId))
        {
            var user = await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user?.PersonId.HasValue == true)
            {
                var ownedAcc = await db.Accounts.AsNoTracking()
                    .Where(a => a.PrimaryPersonId == user.PersonId.Value && a.IsActive)
                    .Select(a => (Guid?)a.Id)
                    .FirstOrDefaultAsync(ct);
                if (ownedAcc.HasValue) return ownedAcc.Value;

                var roleAcc = await db.PropertyRoles.AsNoTracking()
                    .Where(r => r.PersonId == user.PersonId.Value && r.Status == PropertyRoleStatus.Active)
                    .Select(r => (Guid?)r.AccountId)
                    .FirstOrDefaultAsync(ct);
                if (roleAcc.HasValue) return roleAcc.Value;
            }
        }

        var propIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (propIds.Count > 0)
        {
            var propAcc = await db.Properties.AsNoTracking()
                .Where(p => propIds.Contains(p.Id) && p.AccountId != null)
                .Select(p => p.AccountId)
                .FirstOrDefaultAsync(ct);
            if (propAcc.HasValue) return propAcc.Value;
        }

        return await db.Accounts.AsNoTracking().Where(a => a.IsActive).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);
    }

    public static async Task<Domain.Entities.SmsWallet> EnsureWalletAsync(
        IApplicationDbContext db,
        Guid accountId,
        CancellationToken ct)
    {
        var wallet = await db.SmsWallets
            .FirstOrDefaultAsync(w => w.AccountId == accountId, ct);
        if (wallet != null) return wallet;

        var rateSetting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "SmsUnitPriceKes", ct);
        var threshSetting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "SmsLowBalanceThresholdKes", ct);

        var unitCost = rateSetting != null && decimal.TryParse(rateSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var r) && r > 0m
            ? r : Domain.Entities.SmsWallet.DefaultSmsUnitPriceKes;
        var thresh = threshSetting != null && decimal.TryParse(threshSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var t) && t >= 0m
            ? t : Domain.Entities.SmsWallet.DefaultLowBalanceThresholdKes;

        wallet = Domain.Entities.SmsWallet.Create(accountId, unitCost, thresh, 0m, "System");
        db.SmsWallets.Add(wallet);
        await db.SaveChangesAsync(ct);
        return wallet;
    }

    public static async Task<bool> ShouldHideCostsFromCallerAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid accountId,
        CancellationToken ct)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("Owner") || currentUser.IsInRole("FinanceOfficer"))
            return false;

        if (Guid.TryParse(currentUser.UserId, out var uid))
        {
            var roles = await db.PropertyRoles.AsNoTracking()
                .Where(r => r.AccountId == accountId && r.ApplicationUserId == uid && r.Status == PropertyRoleStatus.Active)
                .Select(r => r.RoleType)
                .ToListAsync(ct);

            if (roles.Any(rt => rt is PropertyRoleType.Landlord or PropertyRoleType.Developer or PropertyRoleType.PropertyManager or PropertyRoleType.Agency or PropertyRoleType.Accountant))
                return false;

            if (roles.Contains(PropertyRoleType.Caretaker))
                return true;
        }

        return currentUser.IsInRole("Staff");
    }

    /// <summary>
    /// All-or-nothing SMS wallet deduction and dispatch check.
    /// Blocks the entire batch when MessagesRemaining &lt; recipients.Count so no partial bills are ever sent.
    /// </summary>
    public static async Task<int> ChargeAndSendBatchAsync(
        IApplicationDbContext db,
        ISmsGatewayService? smsGateway,
        Guid accountId,
        string category,
        string batchReference,
        List<(string PhoneDigits, string Message)> messages,
        string performedBy,
        CancellationToken ct)
    {
        if (messages.Count == 0)
            throw new ValidationException("No recipient phone numbers selected for SMS delivery.");

        var wallet = await EnsureWalletAsync(db, accountId, ct);
        if (wallet.MessagesRemaining < messages.Count)
        {
            throw new ValidationException(
                $"Insufficient SMS credits: need {messages.Count} SMS for all recipients, but only {wallet.MessagesRemaining} SMS remain. " +
                "Ask the Owner or Property Manager to top up the SMS wallet before sending.");
        }

        var tx = wallet.DebitMessages(
            messages.Count,
            category,
            batchReference,
            $"{category}: {messages.Count} SMS dispatched",
            performedBy);
        db.SmsWalletTransactions.Add(tx);
        await db.SaveChangesAsync(ct);

        var sentCount = 0;
        if (smsGateway != null)
        {
            var senderId = await db.Accounts.AsNoTracking()
                .Where(a => a.Id == accountId)
                .Select(a => a.ActiveSenderId)
                .FirstOrDefaultAsync(ct) ?? Domain.Entities.Account.DefaultSharedSenderId;

            foreach (var (phoneDigits, body) in messages)
            {
                await smsGateway.SendSmsWithSenderAsync(phoneDigits, body, senderId, ct);
                sentCount++;
            }
        }
        else
        {
            sentCount = messages.Count;
        }

        return sentCount;
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetSmsWalletOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetSmsWalletOverviewQuery, SmsWalletOverviewDto?>
{
    public async Task<SmsWalletOverviewDto?> Handle(GetSmsWalletOverviewQuery request, CancellationToken ct)
    {
        var accountId = await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, request.AccountId, ct);
        if (!accountId.HasValue) return null;

        var account = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == accountId.Value, ct);
        var wallet = await SmsWalletHelper.EnsureWalletAsync(db, accountId.Value, ct);
        var hideCosts = await SmsWalletHelper.ShouldHideCostsFromCallerAsync(db, currentUser, accountId.Value, ct);

        var txs = await db.SmsWalletTransactions.AsNoTracking()
            .Where(t => t.WalletId == wallet.Id)
            .OrderByDescending(t => t.OccurredAtUtc)
            .Take(50)
            .ToListAsync(ct);

        return new SmsWalletOverviewDto(
            wallet.Id,
            account.Id,
            account.Name,
            CanSeeCosts: !hideCosts,
            CanTopUp: !hideCosts,
            BalanceKes: hideCosts ? null : wallet.BalanceKes,
            UnitCostKes: hideCosts ? null : wallet.UnitCostKes,
            LowBalanceThresholdKes: hideCosts ? null : wallet.LowBalanceThresholdKes,
            MessagesRemaining: wallet.MessagesRemaining,
            IsLowBalance: wallet.IsLowBalance,
            TotalTopUpsKes: hideCosts ? null : wallet.TotalTopUpsKes,
            TotalMessagesSent: wallet.TotalMessagesSent,
            LastTopUpAtUtc: wallet.LastTopUpAtUtc,
            Transactions: txs.Select(t => new SmsWalletTransactionDto(
                t.Id,
                t.Type,
                hideCosts ? null : t.AmountKes,
                hideCosts ? null : t.BalanceAfterKes,
                t.MessageCount,
                t.Reference,
                t.Description,
                t.Category,
                t.Status,
                t.PerformedBy,
                t.OccurredAtUtc)).ToList());
    }
}

public class PreviewBulkSmsCostHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<PreviewBulkSmsCostQuery, BulkSmsCostPreviewDto>
{
    public async Task<BulkSmsCostPreviewDto> Handle(PreviewBulkSmsCostQuery request, CancellationToken ct)
    {
        var accountId = await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, request.AccountId, ct)
            ?? throw new ValidationException("Account not found for SMS wallet preview.");

        var wallet = await SmsWalletHelper.EnsureWalletAsync(db, accountId, ct);
        var hideCosts = await SmsWalletHelper.ShouldHideCostsFromCallerAsync(db, currentUser, accountId, ct);
        var count = Math.Max(0, request.RecipientCount);
        var remaining = wallet.MessagesRemaining;
        var sufficient = remaining >= count;
        var shortfall = sufficient ? 0 : (count - remaining);
        var estimatedCost = Math.Round(count * wallet.UnitCostKes, 2, MidpointRounding.AwayFromZero);

        var statusMsg = sufficient
            ? $"Ready to send {count} SMS ({remaining - count} SMS will remain)."
            : $"Not enough SMS credits: need {count} SMS, only {remaining} available. Owner or Manager must top up first.";

        return new BulkSmsCostPreviewDto(
            accountId,
            count,
            remaining,
            sufficient,
            shortfall,
            !hideCosts,
            hideCosts ? null : wallet.UnitCostKes,
            hideCosts ? null : estimatedCost,
            hideCosts ? null : wallet.BalanceKes,
            statusMsg);
    }
}

public class InitiateSmsWalletTopUpHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IPaymentGatewayService paymentGateway)
    : IRequestHandler<InitiateSmsWalletTopUpCommand, InitiateSmsWalletTopUpResultDto>
{
    public async Task<InitiateSmsWalletTopUpResultDto> Handle(InitiateSmsWalletTopUpCommand request, CancellationToken ct)
    {
        if (request.AmountKes < 10m || request.AmountKes > 150000m)
            throw new ValidationException("Top-up amount must be between KES 10 and KES 150,000.");

        var accountId = await SmsWalletHelper.ResolveAccountIdAsync(db, currentUser, request.AccountId, ct)
            ?? throw new ValidationException("Account not found.");

        if (await SmsWalletHelper.ShouldHideCostsFromCallerAsync(db, currentUser, accountId, ct))
            throw new ForbiddenException("Only Owners or Property Managers can initiate SMS wallet top-ups.");

        var wallet = await SmsWalletHelper.EnsureWalletAsync(db, accountId, ct);
        var phoneDigits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var accountRef = $"SMSW-{wallet.Id.ToString("N")[..6].ToUpperInvariant()}";

        var checkoutId = await paymentGateway.InitiatePushAsync(
            PaymentChannel.MpesaPaybill,
            phoneDigits,
            request.AmountKes,
            accountRef,
            ct);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";
        var tx = SmsWalletTransaction.CreatePendingTopUp(
            wallet.Id,
            accountId,
            request.AmountKes,
            wallet.BalanceKes,
            accountRef,
            checkoutId,
            actor);
        db.SmsWalletTransactions.Add(tx);
        await db.SaveChangesAsync(ct);

        var estSms = wallet.UnitCostKes > 0 ? (int)Math.Floor(request.AmountKes / wallet.UnitCostKes) : 0;
        return new InitiateSmsWalletTopUpResultDto(
            tx.Id,
            checkoutId,
            request.AmountKes,
            estSms,
            $"M-Pesa prompt sent to {PhoneNormalizer.ToE164(phoneDigits)} for KES {request.AmountKes:N0}. Enter your PIN on your phone.");
    }
}

public class ConfirmSmsWalletTopUpCallbackHandler(IApplicationDbContext db)
    : IRequestHandler<ConfirmSmsWalletTopUpCallbackCommand, bool>
{
    public async Task<bool> Handle(ConfirmSmsWalletTopUpCallbackCommand request, CancellationToken ct)
    {
        var tx = await db.SmsWalletTransactions
            .FirstOrDefaultAsync(t => t.ExternalCheckoutId == request.CheckoutId && t.Status == "Pending", ct);
        if (tx == null) return false;

        if (!request.Succeeded)
        {
            tx.MarkTopUpFailed(request.FailureReason ?? "M-Pesa top-up declined");
            await db.SaveChangesAsync(ct);
            return true;
        }

        var wallet = await db.SmsWallets.FirstAsync(w => w.Id == tx.WalletId, ct);
        var amountToCredit = request.AmountConfirmed > 0m ? request.AmountConfirmed : tx.AmountKes;
        var dummyCreditTx = wallet.CreditTopUp(amountToCredit, request.ReceiptRef, tx.PerformedBy, request.CheckoutId);
        // Mark the existing pending transaction completed rather than adding a second row
        tx.MarkTopUpCompleted(wallet.BalanceKes, request.ReceiptRef);
        await db.SaveChangesAsync(ct);
        _ = dummyCreditTx;
        return true;
    }
}

public class SyncSmsWalletTopUpHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IDarajaManagementService? daraja = null)
    : IRequestHandler<SyncSmsWalletTopUpCommand, SmsWalletOverviewDto>
{
    public async Task<SmsWalletOverviewDto> Handle(SyncSmsWalletTopUpCommand request, CancellationToken ct)
    {
        var tx = await db.SmsWalletTransactions
            .FirstOrDefaultAsync(t => t.ExternalCheckoutId == request.CheckoutRequestId, ct)
            ?? throw new NotFoundException(nameof(SmsWalletTransaction), request.CheckoutRequestId);

        if (tx.Status == "Pending" && daraja != null)
        {
            var res = await daraja.QueryStkPushStatusAsync(request.CheckoutRequestId, ct);
            if (res.IsCompleted)
            {
                await new ConfirmSmsWalletTopUpCallbackHandler(db).Handle(
                    new ConfirmSmsWalletTopUpCallbackCommand(
                        request.CheckoutRequestId,
                        $"STK-{request.CheckoutRequestId[..Math.Min(10, request.CheckoutRequestId.Length)]}",
                        tx.AmountKes,
                        res.Succeeded,
                        res.ResultDescription), ct);
            }
        }

        return (await new GetSmsWalletOverviewHandler(db, currentUser).Handle(new GetSmsWalletOverviewQuery(tx.AccountId), ct))!;
    }
}
