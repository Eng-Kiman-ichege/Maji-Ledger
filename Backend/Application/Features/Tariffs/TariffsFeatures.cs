using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.Tariffs;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record TariffTierDto(
    Guid Id,
    int TierOrder,
    decimal FromUnits,
    decimal? ToUnits,
    decimal RatePerUnit);

public record WaterTariffDto(
    Guid Id,
    Guid? PropertyId,
    string Name,
    string? Description,
    BillingCycle BillingCycle,
    decimal BaseCharge,
    decimal UnitRate,
    bool IsTiered,
    bool IsActive,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    List<TariffTierDto> Tiers,
    Guid? ApartmentId = null,
    string? PropertyName = null,
    string? BuildingName = null,
    string? UnitNumber = null);

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetTariffsQuery(Guid? PropertyId = null, Guid? ApartmentId = null) : IRequest<List<WaterTariffDto>>;

public record GetTariffQuery(Guid Id) : IRequest<WaterTariffDto>;

// ── Commands ──────────────────────────────────────────────────────────────────

public record CreateFlatTariffCommand(
    string Name,
    decimal UnitRate,
    decimal BaseCharge = 0,
    BillingCycle BillingCycle = BillingCycle.PerUnit,
    Guid? PropertyId = null,
    DateTime? EffectiveFrom = null,
    string? CreatedBy = null,
    Guid? ApartmentId = null,
    string? Description = null) : IRequest<Guid>;

public record CreateTieredTariffTierInput(
    int TierOrder,
    decimal FromUnits,
    decimal RatePerUnit,
    decimal? ToUnits = null);

public record CreateTieredTariffCommand(
    string Name,
    List<CreateTieredTariffTierInput> Tiers,
    decimal BaseCharge = 0,
    BillingCycle BillingCycle = BillingCycle.PerUnit,
    Guid? PropertyId = null,
    DateTime? EffectiveFrom = null,
    string? CreatedBy = null,
    Guid? ApartmentId = null,
    string? Description = null) : IRequest<Guid>;

public record UpdateTariffCommand(
    Guid Id,
    string Name,
    decimal UnitRate,
    decimal BaseCharge = 0,
    bool IsTiered = false,
    BillingCycle BillingCycle = BillingCycle.PerUnit,
    Guid? PropertyId = null,
    Guid? ApartmentId = null,
    string? Description = null,
    List<CreateTieredTariffTierInput>? Tiers = null,
    string? UpdatedBy = null) : IRequest<Unit>;

public record DeactivateTariffCommand(
    Guid Id,
    string? UpdatedBy = null) : IRequest<Unit>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetTariffsHandler(IApplicationDbContext db)
    : IRequestHandler<GetTariffsQuery, List<WaterTariffDto>>
{
    public async Task<List<WaterTariffDto>> Handle(GetTariffsQuery request, CancellationToken ct)
    {
        var query = db.WaterTariffs
            .Include(t => t.Tiers)
            .Include(t => t.Property)
            .Include(t => t.Apartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .Where(t => t.IsActive);

        if (request.ApartmentId.HasValue)
            query = query.Where(t => t.ApartmentId == request.ApartmentId || (t.ApartmentId == null && t.PropertyId == request.PropertyId) || (t.PropertyId == null && t.ApartmentId == null));
        else if (request.PropertyId.HasValue)
            query = query.Where(t => t.PropertyId == request.PropertyId || (t.PropertyId == null && t.ApartmentId == null));

        var tariffs = await query.OrderBy(t => t.Name).ToListAsync(ct);

        return tariffs.Select(TariffDtoMapper.MapToDto).ToList();
    }
}

public class GetTariffHandler(IApplicationDbContext db)
    : IRequestHandler<GetTariffQuery, WaterTariffDto>
{
    public async Task<WaterTariffDto> Handle(GetTariffQuery request, CancellationToken ct)
    {
        var tariff = await db.WaterTariffs
            .Include(t => t.Tiers)
            .Include(t => t.Property)
            .Include(t => t.Apartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .FirstOrDefaultAsync(t => t.Id == request.Id, ct)
            ?? throw new NotFoundException(nameof(WaterTariff), request.Id);

        return TariffDtoMapper.MapToDto(tariff);
    }
}

public class CreateFlatTariffHandler(IApplicationDbContext db)
    : IRequestHandler<CreateFlatTariffCommand, Guid>
{
    public async Task<Guid> Handle(CreateFlatTariffCommand cmd, CancellationToken ct)
    {
        if (cmd.UnitRate <= 0)
            throw new ValidationException("Unit rate must be greater than zero.");

        var propertyId = cmd.PropertyId;
        if (cmd.ApartmentId.HasValue)
        {
            var apt = await db.Apartments
                .Include(a => a.Building)
                .FirstOrDefaultAsync(a => a.Id == cmd.ApartmentId.Value, ct)
                ?? throw new NotFoundException(nameof(Apartment), cmd.ApartmentId.Value);

            propertyId ??= apt.Building.PropertyId;
        }

        var tariff = WaterTariff.CreateFlat(
            cmd.Name,
            cmd.UnitRate,
            cmd.BaseCharge,
            cmd.BillingCycle,
            propertyId,
            cmd.EffectiveFrom,
            cmd.CreatedBy,
            cmd.ApartmentId,
            cmd.Description);

        db.WaterTariffs.Add(tariff);
        await db.SaveChangesAsync(ct);
        return tariff.Id;
    }
}

public class CreateTieredTariffHandler(IApplicationDbContext db)
    : IRequestHandler<CreateTieredTariffCommand, Guid>
{
    public async Task<Guid> Handle(CreateTieredTariffCommand cmd, CancellationToken ct)
    {
        if (cmd.Tiers == null || cmd.Tiers.Count == 0)
            throw new ValidationException("At least one tier must be provided for a tiered tariff.");

        var propertyId = cmd.PropertyId;
        if (cmd.ApartmentId.HasValue)
        {
            var apt = await db.Apartments
                .Include(a => a.Building)
                .FirstOrDefaultAsync(a => a.Id == cmd.ApartmentId.Value, ct)
                ?? throw new NotFoundException(nameof(Apartment), cmd.ApartmentId.Value);

            propertyId ??= apt.Building.PropertyId;
        }

        var tariff = WaterTariff.CreateTiered(
            cmd.Name,
            cmd.BaseCharge,
            cmd.BillingCycle,
            propertyId,
            cmd.EffectiveFrom,
            cmd.CreatedBy,
            cmd.ApartmentId,
            cmd.Description);

        db.WaterTariffs.Add(tariff);

        foreach (var tierInput in cmd.Tiers)
        {
            var tier = TariffTier.Create(
                tariff.Id,
                tierInput.TierOrder,
                tierInput.FromUnits,
                tierInput.RatePerUnit,
                tierInput.ToUnits);

            db.TariffTiers.Add(tier);
        }

        await db.SaveChangesAsync(ct);
        return tariff.Id;
    }
}

public class UpdateTariffHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateTariffCommand, Unit>
{
    public async Task<Unit> Handle(UpdateTariffCommand cmd, CancellationToken ct)
    {
        var tariff = await db.WaterTariffs
            .Include(t => t.Tiers)
            .FirstOrDefaultAsync(t => t.Id == cmd.Id, ct)
            ?? throw new NotFoundException(nameof(WaterTariff), cmd.Id);

        if (cmd.IsTiered)
        {
            if (cmd.Tiers == null || cmd.Tiers.Count == 0)
                throw new ValidationException("At least one tier must be provided for a tiered tariff.");
        }
        else if (cmd.UnitRate <= 0)
        {
            throw new ValidationException("Unit rate must be greater than zero.");
        }

        var propertyId = cmd.PropertyId;
        if (cmd.ApartmentId.HasValue)
        {
            var apt = await db.Apartments
                .Include(a => a.Building)
                .FirstOrDefaultAsync(a => a.Id == cmd.ApartmentId.Value, ct)
                ?? throw new NotFoundException(nameof(Apartment), cmd.ApartmentId.Value);

            propertyId ??= apt.Building.PropertyId;
        }

        tariff.UpdateDetails(
            cmd.Name.Trim(),
            cmd.Description?.Trim(),
            cmd.UnitRate,
            cmd.BaseCharge,
            cmd.IsTiered,
            cmd.BillingCycle,
            propertyId,
            cmd.ApartmentId,
            cmd.UpdatedBy);

        if (cmd.Tiers != null)
        {
            foreach (var existingTier in tariff.Tiers.ToList())
                db.TariffTiers.Remove(existingTier);

            if (cmd.IsTiered)
            {
                foreach (var tierInput in cmd.Tiers)
                {
                    db.TariffTiers.Add(TariffTier.Create(
                        tariff.Id,
                        tierInput.TierOrder,
                        tierInput.FromUnits,
                        tierInput.RatePerUnit,
                        tierInput.ToUnits));
                }
            }
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class DeactivateTariffHandler(IApplicationDbContext db)
    : IRequestHandler<DeactivateTariffCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateTariffCommand cmd, CancellationToken ct)
    {
        var tariff = await db.WaterTariffs
            .FirstOrDefaultAsync(t => t.Id == cmd.Id, ct)
            ?? throw new NotFoundException(nameof(WaterTariff), cmd.Id);

        tariff.Expire(cmd.UpdatedBy ?? "Admin");
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ── Private mapper ────────────────────────────────────────────────────────────

file static class TariffDtoMapper
{
    internal static WaterTariffDto MapToDto(WaterTariff t)
    {
        var apt = t.Apartment;
        var bld = apt?.Building;
        var propName = t.Property?.Name ?? bld?.Property?.Name;
        return new(
            t.Id,
            t.PropertyId,
            t.Name,
            t.Description,
            t.BillingCycle,
            t.BaseCharge,
            t.UnitRate,
            t.IsTiered,
            t.IsActive,
            t.EffectiveFrom,
            t.EffectiveTo,
            t.Tiers.OrderBy(tier => tier.TierOrder)
                .Select(tier => new TariffTierDto(
                    tier.Id,
                    tier.TierOrder,
                    tier.FromUnits,
                    tier.ToUnits,
                    tier.RatePerUnit))
                .ToList(),
            t.ApartmentId,
            propName,
            bld?.Name,
            apt?.UnitNumber);
    }
}
