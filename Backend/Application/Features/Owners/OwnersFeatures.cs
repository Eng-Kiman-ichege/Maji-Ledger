using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.Finance;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Owners;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record OwnerDto(
    Guid Id,
    string FullName,
    string PhoneNumber,
    string? Email,
    string? NationalId,
    string? KraPin,
    bool IsActive,
    int OwnedPropertiesCount);

public record OwnerPropertyContractDto(
    Guid OwnershipId,
    Guid PropertyId,
    string PropertyName,
    string? Location,
    int UnitCount,
    int OccupiedUnits,
    ManagementContractType ContractType,
    ManagementCommissionType CommissionModel,
    decimal CommissionPercent,
    decimal FixedCommissionAmountKes,
    int RemittanceDayOfMonth,
    decimal ExpenseApprovalLimitKes,
    string? ContractNotes,
    string RemittanceStatus, // "CollectionOnly" | "Paid" | "Finalized" | "NoStatementYet"
    string? LatestStatementRef,
    string? LatestBillingPeriod,
    decimal LatestNetDueKes,
    string? LatestPaymentReference,
    DateTime? LatestPaidAtUtc);

public record OwnerPortfolioItemDto(
    Guid OwnerId,
    string FullName,
    string PhoneNumber,
    string? Email,
    bool IsActive,
    int PropertiesCount,
    decimal TotalRemittedOrDueKes,
    string OverallRemittanceStatus,
    List<OwnerPropertyContractDto> Properties);

public record UnassignedOwnerPropertyDto(
    Guid PropertyId,
    string PropertyName,
    string? Location,
    int UnitCount,
    ManagementContractType ContractType,
    ManagementCommissionType CommissionModel,
    decimal CommissionPercent,
    decimal FixedCommissionAmountKes,
    int RemittanceDayOfMonth,
    decimal ExpenseApprovalLimitKes);

public record PendingOwnerHandoverDto(
    Guid ReferralId,
    Guid PropertyId,
    string PropertyName,
    string LandlordName,
    string MaskedPhone,
    CaretakerReferralStatus Status,
    DateTime CreatedAtUtc);

public record OwnersPortfolioDto(
    bool HasFullControlContract,
    List<OwnerPortfolioItemDto> Owners,
    List<UnassignedOwnerPropertyDto> UnassignedProperties,
    List<OwnerRemittanceStatementDto> StatementsSent,
    List<PendingOwnerHandoverDto> PendingInvites);

public record InviteOwnerResultDto(
    Guid OwnerId,
    Guid OwnershipId,
    bool SmsSent,
    string Message);

public record PropertyOwnershipDto(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string OwnerPhone,
    Guid PropertyId,
    string PropertyName,
    OwnershipRole Role,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    bool IsCurrent);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetOwnersQuery : IRequest<List<OwnerDto>>;

public record GetOwnerQuery(Guid Id) : IRequest<OwnerDto>;

public record GetPropertyOwnersQuery(Guid PropertyId) : IRequest<List<PropertyOwnershipDto>>;

public record GetOwnersPortfolioQuery : IRequest<OwnersPortfolioDto>;

public record InviteOwnerCommand(
    Guid PropertyId,
    string FullName,
    string PhoneNumber,
    string? Email = null,
    string? SiteOriginUrl = null) : IRequest<InviteOwnerResultDto>;

// ── Commands ──────────────────────────────────────────────────────────────────

public record CreateOwnerCommand(
    string FullName,
    string PhoneNumber,
    string? Email = null,
    string? NationalId = null,
    string? KraPin = null,
    string? CreatedBy = null) : IRequest<Guid>;

public record AssignPropertyOwnershipCommand(
    Guid OwnerId,
    Guid PropertyId,
    OwnershipRole Role = OwnershipRole.PrimaryOwner,
    string? CreatedBy = null) : IRequest<Guid>;

public record RemovePropertyOwnershipCommand(
    Guid OwnershipId) : IRequest<Unit>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetOwnersHandler(IApplicationDbContext db)
    : IRequestHandler<GetOwnersQuery, List<OwnerDto>>
{
    public async Task<List<OwnerDto>> Handle(GetOwnersQuery request, CancellationToken ct)
        => await db.Owners
            .Where(o => o.IsActive)
            .OrderBy(o => o.FullName)
            .Select(o => new OwnerDto(
                o.Id,
                o.FullName,
                o.PhoneNumber,
                o.Email,
                o.NationalId,
                o.KraPin,
                o.IsActive,
                o.Ownerships.Count(po => po.EffectiveTo == null)))
            .ToListAsync(ct);
}

public class GetOwnerHandler(IApplicationDbContext db)
    : IRequestHandler<GetOwnerQuery, OwnerDto>
{
    public async Task<OwnerDto> Handle(GetOwnerQuery request, CancellationToken ct)
    {
        var owner = await db.Owners
            .Where(o => o.Id == request.Id && o.IsActive)
            .Select(o => new OwnerDto(
                o.Id,
                o.FullName,
                o.PhoneNumber,
                o.Email,
                o.NationalId,
                o.KraPin,
                o.IsActive,
                o.Ownerships.Count(po => po.EffectiveTo == null)))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(nameof(Owner), request.Id);

        return owner;
    }
}

public class GetPropertyOwnersHandler(IApplicationDbContext db)
    : IRequestHandler<GetPropertyOwnersQuery, List<PropertyOwnershipDto>>
{
    public async Task<List<PropertyOwnershipDto>> Handle(GetPropertyOwnersQuery request, CancellationToken ct)
        => await db.PropertyOwnerships
            .Where(po => po.PropertyId == request.PropertyId)
            .Include(po => po.Owner)
            .Include(po => po.Property)
            .OrderByDescending(po => po.EffectiveFrom)
            .Select(po => new PropertyOwnershipDto(
                po.Id,
                po.OwnerId,
                po.Owner.FullName,
                po.Owner.PhoneNumber,
                po.PropertyId,
                po.Property.Name,
                po.Role,
                po.EffectiveFrom,
                po.EffectiveTo,
                po.EffectiveTo == null))
            .ToListAsync(ct);
}

public class CreateOwnerHandler(IApplicationDbContext db)
    : IRequestHandler<CreateOwnerCommand, Guid>
{
    public async Task<Guid> Handle(CreateOwnerCommand cmd, CancellationToken ct)
    {
        if (await db.Owners.AnyAsync(o => o.PhoneNumber == cmd.PhoneNumber && o.IsActive, ct))
            throw new ConflictException($"An owner with phone number '{cmd.PhoneNumber}' already exists.");

        var owner = Owner.Create(cmd.FullName, cmd.PhoneNumber, cmd.Email, cmd.NationalId, cmd.KraPin, cmd.CreatedBy);
        db.Owners.Add(owner);
        await db.SaveChangesAsync(ct);
        return owner.Id;
    }
}

public class AssignPropertyOwnershipHandler(IApplicationDbContext db)
    : IRequestHandler<AssignPropertyOwnershipCommand, Guid>
{
    public async Task<Guid> Handle(AssignPropertyOwnershipCommand cmd, CancellationToken ct)
    {
        if (!await db.Owners.AnyAsync(o => o.Id == cmd.OwnerId && o.IsActive, ct))
            throw new NotFoundException(nameof(Owner), cmd.OwnerId);

        if (!await db.Properties.AnyAsync(p => p.Id == cmd.PropertyId && p.IsActive, ct))
            throw new NotFoundException(nameof(Property), cmd.PropertyId);

        var existing = await db.PropertyOwnerships
            .FirstOrDefaultAsync(po => po.OwnerId == cmd.OwnerId && po.PropertyId == cmd.PropertyId && po.EffectiveTo == null, ct);

        if (existing is not null)
            throw new ConflictException("This owner is already currently assigned to this property.");

        var ownership = PropertyOwnership.Create(cmd.OwnerId, cmd.PropertyId, cmd.Role, cmd.CreatedBy);
        db.PropertyOwnerships.Add(ownership);
        await db.SaveChangesAsync(ct);
        return ownership.Id;
    }
}

public class RemovePropertyOwnershipHandler(IApplicationDbContext db)
    : IRequestHandler<RemovePropertyOwnershipCommand, Unit>
{
    public async Task<Unit> Handle(RemovePropertyOwnershipCommand cmd, CancellationToken ct)
    {
        var ownership = await db.PropertyOwnerships.FindAsync([cmd.OwnershipId], ct)
            ?? throw new NotFoundException(nameof(PropertyOwnership), cmd.OwnershipId);

        ownership.Close();
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class GetOwnersPortfolioHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetOwnersPortfolioQuery, OwnersPortfolioDto>
{
    public async Task<OwnersPortfolioDto> Handle(GetOwnersPortfolioQuery request, CancellationToken ct)
    {
        var accessibleIds = await SetupAccessHelper.GetAccessiblePropertyIdsAsync(db, currentUser, ct);
        if (accessibleIds.Count == 0)
        {
            return new OwnersPortfolioDto(false, [], [], [], []);
        }

        var properties = await db.Properties.AsNoTracking()
            .Where(p => accessibleIds.Contains(p.Id) && p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        var propMap = properties.ToDictionary(p => p.Id);

        var contracts = await db.ManagementContracts.AsNoTracking()
            .Where(c => accessibleIds.Contains(c.PropertyId) && c.IsActive)
            .ToDictionaryAsync(c => c.PropertyId, ct);

        var units = await db.Apartments.AsNoTracking()
            .Where(a => a.PropertyId.HasValue && accessibleIds.Contains(a.PropertyId.Value) && !a.IsArchived && !a.IsDeleted)
            .Select(a => new { PropertyId = a.PropertyId!.Value, a.IsOccupied })
            .ToListAsync(ct);
        var unitStats = units.GroupBy(u => u.PropertyId)
            .ToDictionary(g => g.Key, g => (Total: g.Count(), Occupied: g.Count(x => x.IsOccupied)));

        var statements = await db.OwnerRemittanceStatements.AsNoTracking()
            .Where(s => accessibleIds.Contains(s.PropertyId))
            .OrderByDescending(s => s.BillingPeriod)
            .ThenByDescending(s => s.CreatedAt)
            .Take(120)
            .ToListAsync(ct);

        var latestStmtByProp = statements
            .GroupBy(s => s.PropertyId)
            .ToDictionary(g => g.Key, g => g.First());

        var ownerships = await db.PropertyOwnerships.AsNoTracking()
            .Include(po => po.Owner)
            .Where(po => accessibleIds.Contains(po.PropertyId) && po.EffectiveTo == null && po.Owner.IsActive)
            .ToListAsync(ct);

        var assignedPropIds = ownerships.Select(po => po.PropertyId).ToHashSet();

        var ownerItems = ownerships
            .GroupBy(po => po.Owner)
            .OrderBy(g => g.Key.FullName)
            .Select(group =>
            {
                var owner = group.Key;
                var props = group.Select(po =>
                {
                    var prop = propMap.GetValueOrDefault(po.PropertyId);
                    contracts.TryGetValue(po.PropertyId, out var c);
                    unitStats.TryGetValue(po.PropertyId, out var us);
                    latestStmtByProp.TryGetValue(po.PropertyId, out var st);

                    var cType = c?.ContractType ?? ManagementContractType.CollectionOnly;
                    var remStatus = cType == ManagementContractType.CollectionOnly
                        ? "Paid straight to owner"
                        : (st?.Status ?? "Pending Statement");

                    return new OwnerPropertyContractDto(
                        po.Id,
                        po.PropertyId,
                        prop?.Name ?? "Property",
                        prop?.Town ?? prop?.County ?? prop?.PhysicalAddress,
                        us.Total,
                        us.Occupied,
                        cType,
                        c?.CommissionModel ?? ManagementCommissionType.Percentage,
                        c?.CommissionPercent ?? 10m,
                        c?.FixedCommissionAmountKes ?? 0m,
                        c?.RemittanceDayOfMonth ?? 5,
                        c?.ExpenseApprovalLimitKes ?? 5000m,
                        c?.Notes,
                        remStatus,
                        st?.StatementReference,
                        st?.BillingPeriod,
                        st?.NetRemittanceDueKes ?? 0m,
                        st?.PaymentReference,
                        st?.PaidAtUtc);
                }).ToList();

                var hasFull = props.Any(x => x.ContractType == ManagementContractType.FullControl);
                var overallStatus = !hasFull
                    ? "Collection Only"
                    : props.Any(x => x.ContractType == ManagementContractType.FullControl && x.RemittanceStatus == "Finalized")
                        ? "Remittance Due"
                        : props.Any(x => x.RemittanceStatus == "Paid")
                            ? "Up to Date"
                            : "Pending Statement";

                return new OwnerPortfolioItemDto(
                    owner.Id,
                    owner.FullName,
                    owner.PhoneNumber,
                    owner.Email,
                    owner.IsActive,
                    props.Count,
                    props.Where(p => p.ContractType == ManagementContractType.FullControl).Sum(p => p.LatestNetDueKes),
                    overallStatus,
                    props);
            })
            .ToList();

        var unassigned = properties
            .Where(p => !assignedPropIds.Contains(p.Id))
            .Select(p =>
            {
                contracts.TryGetValue(p.Id, out var c);
                unitStats.TryGetValue(p.Id, out var us);
                return new UnassignedOwnerPropertyDto(
                    p.Id,
                    p.Name,
                    p.Town ?? p.County ?? p.PhysicalAddress,
                    us.Total,
                    c?.ContractType ?? ManagementContractType.CollectionOnly,
                    c?.CommissionModel ?? ManagementCommissionType.Percentage,
                    c?.CommissionPercent ?? 10m,
                    c?.FixedCommissionAmountKes ?? 0m,
                    c?.RemittanceDayOfMonth ?? 5,
                    c?.ExpenseApprovalLimitKes ?? 5000m);
            })
            .ToList();

        var stmtDtos = statements
            .Select(s => GenerateOwnerRemittanceStatementHandler.MapStatement(
                s, propMap.GetValueOrDefault(s.PropertyId)?.Name ?? "Property"))
            .ToList();

        var pendingInvites = await db.CaretakerReferrals.AsNoTracking()
            .Where(r => accessibleIds.Contains(r.PropertyId) &&
                        r.Status == CaretakerReferralStatus.PendingOwnerAcceptance)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new PendingOwnerHandoverDto(
                r.Id,
                r.PropertyId,
                propMap.ContainsKey(r.PropertyId) ? propMap[r.PropertyId].Name : "Property",
                r.LandlordName,
                PhoneNormalizer.Mask(r.LandlordPhoneE164),
                r.Status,
                r.CreatedAt))
            .ToListAsync(ct);

        var anyFullControl = contracts.Values.Any(c => c.ContractType == ManagementContractType.FullControl);

        return new OwnersPortfolioDto(
            anyFullControl,
            ownerItems,
            unassigned,
            stmtDtos,
            pendingInvites);
    }
}

public class InviteOwnerHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<InviteOwnerCommand, InviteOwnerResultDto>
{
    public async Task<InviteOwnerResultDto> Handle(InviteOwnerCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ValidationException("FullName", "Owner full name is required.");
        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
            throw new ValidationException("PhoneNumber", "Owner phone number is required.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);
        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var name = request.FullName.Trim();
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        var actor = currentUser.Email ?? currentUser.UserId ?? "Manager";

        var owner = await db.Owners
            .FirstOrDefaultAsync(o => (o.PhoneNumber == e164 || o.PhoneNumber == digits || o.PhoneNumber == request.PhoneNumber.Trim()) && o.IsActive, ct);

        if (owner == null)
        {
            owner = Owner.Create(name, e164, email, address: prop.PhysicalAddress, createdBy: actor);
            db.Owners.Add(owner);
            await db.SaveChangesAsync(ct);
        }

        var existingOwnership = await db.PropertyOwnerships
            .FirstOrDefaultAsync(po => po.OwnerId == owner.Id && po.PropertyId == prop.Id && po.EffectiveTo == null, ct);

        PropertyOwnership ownership;
        if (existingOwnership == null)
        {
            var hasPrimary = await db.PropertyOwnerships
                .AnyAsync(po => po.PropertyId == prop.Id && po.Role == OwnershipRole.PrimaryOwner && po.EffectiveTo == null, ct);
            ownership = PropertyOwnership.Create(
                owner.Id,
                prop.Id,
                hasPrimary ? OwnershipRole.CoOwner : OwnershipRole.PrimaryOwner,
                actor);
            db.PropertyOwnerships.Add(ownership);
        }
        else
        {
            ownership = existingOwnership;
        }

        // Also ensure Person + Landlord PropertyRole (Invited) so owner can sign in via phone OTP seamlessly
        var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
        if (person == null)
        {
            person = Person.Create(e164, name, email, phoneConfirmed: false, createdBy: actor);
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }

        if (account != null)
        {
            var existingRole = await db.PropertyRoles
                .FirstOrDefaultAsync(r => r.PropertyId == prop.Id && r.PersonId == person.Id && r.Status != PropertyRoleStatus.Revoked, ct);
            if (existingRole == null)
            {
                var tpl = PermissionEngine.GetTemplate("Landlord");
                var inviteToken = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
                db.PropertyRoles.Add(PropertyRole.CreateInvite(
                    account.Id, prop.Id, person.Id, null, PropertyRoleType.Landlord,
                    tpl.DisplayName, tpl.Key, PermissionEngine.SerializeMatrix(tpl.DefaultLevels),
                    inviteToken, actor));
            }
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "OwnerInvited",
            $"Owner {name} ({e164}) linked and invited for {prop.Name}", actor));

        await db.SaveChangesAsync(ct);

        var smsSent = false;
        if (smsGateway != null)
        {
            try
            {
                var origin = (request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/');
                var sms = $"MajiLedger: {name}, you have been invited as the Owner of {prop.Name}. Sign in with your phone number at {origin}/login to view statements and contracts.";
                await smsGateway.SendSmsWithSenderAsync(digits, sms, account?.ActiveSenderId, ct);
                smsSent = true;
            }
            catch
            {
                smsSent = false;
            }
        }

        return new InviteOwnerResultDto(
            owner.Id,
            ownership.Id,
            smsSent,
            smsSent
                ? $"Owner {name} linked to {prop.Name} and invited by SMS."
                : $"Owner {name} linked to {prop.Name} (SMS invite queued/skipped).");
    }
}
