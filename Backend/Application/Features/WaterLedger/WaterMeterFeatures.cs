using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.QrCodes;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.WaterLedger;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record WaterMeterDto(
    Guid Id,
    string MeterNumber,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    MeterType Type,
    MeterIntegrationType IntegrationType,
    MeterStatus Status,
    Guid? CurrentApartmentId,
    string? UnitNumber,
    Guid? PropertyId,
    string? PropertyName,
    string? BuildingName,
    DateTime? InstallationDate,
    decimal? LastReading,
    DateTime? LastReadingDate,
    string? Notes,
    string? ActiveQrCodeToken,
    DateTime CreatedAt,
    Guid? TariffId = null,
    string? TariffName = null,
    decimal? EffectiveUnitRate = null,
    decimal? EffectiveBaseCharge = null,
    bool? EffectiveTariffIsTiered = null);

public record WaterMeterDetailDto(
    Guid Id,
    string MeterNumber,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    MeterType Type,
    MeterIntegrationType IntegrationType,
    MeterStatus Status,
    Guid? CurrentApartmentId,
    string? UnitNumber,
    Guid? PropertyId,
    string? PropertyName,
    string? BuildingName,
    DateTime? InstallationDate,
    decimal? LastReading,
    DateTime? LastReadingDate,
    string? Notes,
    string? ActiveQrCodeToken,
    List<MeterAssignmentDto> AssignmentHistory,
    List<MeterReadingItemDto> RecentReadings,
    DateTime CreatedAt,
    Guid? TariffId = null,
    string? TariffName = null,
    decimal? EffectiveUnitRate = null,
    decimal? EffectiveBaseCharge = null,
    bool? EffectiveTariffIsTiered = null);

public record WaterApartmentOptionDto(
    Guid ApartmentId,
    Guid PropertyId,
    string PropertyName,
    Guid BuildingId,
    string BuildingName,
    string UnitNumber,
    Guid? AssignedMeterId,
    string? AssignedMeterNumber);

public record MeterAssignmentDto(
    Guid AssignmentId,
    Guid ApartmentId,
    string UnitNumber,
    DateTime AssignedAt,
    DateTime? UnassignedAt,
    string? AssignedBy);

public record MeterReadingItemDto(
    Guid ReadingId,
    decimal ReadingValue,
    MeterReadingSource Source,
    DateTime ReadAt,
    string? RecordedBy);

// ── Commands ──────────────────────────────────────────────────────────────────

public record RegisterWaterMeterCommand(
    string MeterNumber,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    MeterType Type,
    MeterIntegrationType IntegrationType,
    Guid? ApartmentId = null,
    DateTime? InstallationDate = null,
    string? Notes = null,
    Guid? PropertyId = null,
    string? PropertyName = null,
    string? BuildingName = null,
    string? UnitNumber = null,
    Guid? TariffId = null) : IRequest<Guid>;

public record UpdateWaterMeterCommand(
    Guid Id,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    MeterType Type,
    MeterIntegrationType IntegrationType,
    DateTime? InstallationDate,
    string? Notes,
    string? MeterNumber = null,
    Guid? ApartmentId = null,
    Guid? PropertyId = null,
    string? PropertyName = null,
    string? BuildingName = null,
    string? UnitNumber = null,
    bool UnassignApartment = false,
    Guid? TariffId = null,
    bool ClearTariff = false) : IRequest<Unit>;

public record TransferWaterMeterCommand(
    Guid MeterId,
    Guid? NewApartmentId = null,
    string? Reason = null,
    Guid? PropertyId = null,
    string? PropertyName = null,
    string? BuildingName = null,
    string? UnitNumber = null) : IRequest<Unit>;

public record UpdateWaterMeterStatusCommand(
    Guid MeterId,
    MeterStatus Status,
    string? Notes = null) : IRequest<Unit>;

public record GenerateWaterMeterQrCommand(
    Guid MeterId,
    string? BaseUrl = null,
    Guid? PaymentProviderConfigId = null,
    string? PerformedBy = null) : IRequest<MeterStickerDto>;

public record RevokeWaterMeterQrCommand(
    Guid MeterId,
    string? Reason = null,
    string? PerformedBy = null) : IRequest<Unit>;

// ── Queries ───────────────────────────────────────────────────────────────────

public record GetWaterMetersQuery(
    Guid? PropertyId = null,
    MeterStatus? Status = null,
    MeterType? Type = null,
    string? Search = null) : IRequest<List<WaterMeterDto>>;

public record GetWaterMeterByIdQuery(Guid Id) : IRequest<WaterMeterDetailDto>;

public record GetWaterMeterApartmentsQuery(Guid? PropertyId = null) : IRequest<List<WaterApartmentOptionDto>>;

public record GetWaterMeterQrStickerQuery(Guid MeterId, string? BaseUrl = null) : IRequest<MeterStickerDto>;

// ── Handlers ──────────────────────────────────────────────────────────────────

public class RegisterWaterMeterCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RegisterWaterMeterCommand, Guid>
{
    public async Task<Guid> Handle(RegisterWaterMeterCommand request, CancellationToken ct)
    {
        var cleanMeterNumber = request.MeterNumber.Trim();
        if (string.IsNullOrWhiteSpace(cleanMeterNumber))
            throw new ValidationException("MeterNumber", "Meter number is required.");

        var existing = await db.Meters.AnyAsync(m => m.MeterNumber == cleanMeterNumber, ct);
        if (existing)
            throw new ConflictException($"A water meter with number '{cleanMeterNumber}' already exists.");

        var targetApartmentId = await WaterMeterHelpers.ResolveOrCreateApartmentIdAsync(
            db,
            currentUser,
            request.ApartmentId,
            request.PropertyId,
            request.PropertyName,
            request.BuildingName,
            request.UnitNumber,
            excludeMeterId: null,
            ct);

        if (request.TariffId.HasValue)
        {
            var tariffExists = await db.WaterTariffs.AnyAsync(t => t.Id == request.TariffId.Value && t.IsActive, ct);
            if (!tariffExists)
                throw new NotFoundException(nameof(WaterTariff), request.TariffId.Value);
        }

        var meter = Meter.Create(
            meterNumber: cleanMeterNumber,
            type: request.Type,
            serialNumber: request.SerialNumber?.Trim(),
            currentApartmentId: targetApartmentId,
            createdBy: currentUser.UserId,
            manufacturer: request.Manufacturer?.Trim(),
            model: request.Model?.Trim(),
            integrationType: request.IntegrationType,
            installationDate: request.InstallationDate,
            notes: request.Notes?.Trim());

        if (request.TariffId.HasValue)
            meter.SetTariff(request.TariffId.Value, currentUser.UserId);

        db.Meters.Add(meter);

        if (targetApartmentId.HasValue)
        {
            var assignment = MeterAssignment.Create(meter.Id, targetApartmentId.Value, currentUser.UserId);
            db.MeterAssignments.Add(assignment);
        }

        await db.SaveChangesAsync(ct);
        return meter.Id;
    }
}

public class UpdateWaterMeterCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateWaterMeterCommand, Unit>
{
    public async Task<Unit> Handle(UpdateWaterMeterCommand request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .Include(m => m.Assignments)
            .FirstOrDefaultAsync(m => m.Id == request.Id, ct)
            ?? throw new NotFoundException(nameof(Meter), request.Id);

        if (meter.CurrentApartment?.Building != null && !currentUser.HasPropertyAccess(meter.CurrentApartment.Building.PropertyId))
            throw new ForbiddenException("You do not have permission to edit this meter.");

        if (!string.IsNullOrWhiteSpace(request.MeterNumber))
        {
            var trimmedNewNumber = request.MeterNumber.Trim();
            if (!string.Equals(trimmedNewNumber, meter.MeterNumber, StringComparison.OrdinalIgnoreCase))
            {
                var duplicate = await db.Meters.AnyAsync(m => m.Id != meter.Id && m.MeterNumber == trimmedNewNumber, ct);
                if (duplicate)
                    throw new ConflictException($"A water meter with number '{trimmedNewNumber}' already exists.");
            }
        }

        meter.UpdateDetails(
            request.SerialNumber?.Trim(),
            request.Manufacturer?.Trim(),
            request.Model?.Trim(),
            request.Type,
            request.IntegrationType,
            request.InstallationDate,
            request.Notes?.Trim(),
            currentUser.UserId,
            request.MeterNumber);

        if (request.UnassignApartment)
        {
            var activeAssignment = meter.Assignments.FirstOrDefault(a => a.UnassignedAt == null);
            activeAssignment?.Close();
            meter.UnassignFromApartment(currentUser.UserId);
        }
        else if (request.ApartmentId.HasValue ||
                 request.PropertyId.HasValue ||
                 !string.IsNullOrWhiteSpace(request.PropertyName) ||
                 !string.IsNullOrWhiteSpace(request.UnitNumber))
        {
            var targetApartmentId = await WaterMeterHelpers.ResolveOrCreateApartmentIdAsync(
                db,
                currentUser,
                request.ApartmentId,
                request.PropertyId,
                request.PropertyName,
                request.BuildingName,
                request.UnitNumber,
                excludeMeterId: meter.Id,
                ct);

            if (targetApartmentId.HasValue && targetApartmentId != meter.CurrentApartmentId)
            {
                var activeAssignment = meter.Assignments.FirstOrDefault(a => a.UnassignedAt == null);
                activeAssignment?.Close();
                meter.AssignToApartment(targetApartmentId.Value, currentUser.UserId);
                db.MeterAssignments.Add(MeterAssignment.Create(meter.Id, targetApartmentId.Value, currentUser.UserId));
            }
        }

        if (request.ClearTariff)
        {
            meter.SetTariff(null, currentUser.UserId);
        }
        else if (request.TariffId.HasValue)
        {
            var tariffExists = await db.WaterTariffs.AnyAsync(t => t.Id == request.TariffId.Value && t.IsActive, ct);
            if (!tariffExists)
                throw new NotFoundException(nameof(WaterTariff), request.TariffId.Value);
            meter.SetTariff(request.TariffId.Value, currentUser.UserId);
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class TransferWaterMeterCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<TransferWaterMeterCommand, Unit>
{
    public async Task<Unit> Handle(TransferWaterMeterCommand request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.Assignments)
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), request.MeterId);

        if (meter.CurrentApartment?.Building != null && !currentUser.HasPropertyAccess(meter.CurrentApartment.Building.PropertyId))
            throw new ForbiddenException("You do not have access to transfer this meter.");

        var activeAssignment = meter.Assignments.FirstOrDefault(a => a.UnassignedAt == null);

        var hasTargetInput = request.NewApartmentId.HasValue ||
                             request.PropertyId.HasValue ||
                             !string.IsNullOrWhiteSpace(request.PropertyName) ||
                             !string.IsNullOrWhiteSpace(request.UnitNumber);

        if (!hasTargetInput)
        {
            activeAssignment?.Close();
            meter.UnassignFromApartment(currentUser.UserId);
            await db.SaveChangesAsync(ct);
            return Unit.Value;
        }

        var targetApartmentId = await WaterMeterHelpers.ResolveOrCreateApartmentIdAsync(
            db,
            currentUser,
            request.NewApartmentId,
            request.PropertyId,
            request.PropertyName,
            request.BuildingName,
            request.UnitNumber,
            excludeMeterId: meter.Id,
            ct);

        if (targetApartmentId.HasValue)
        {
            activeAssignment?.Close();
            meter.AssignToApartment(targetApartmentId.Value, currentUser.UserId);
            db.MeterAssignments.Add(MeterAssignment.Create(meter.Id, targetApartmentId.Value, currentUser.UserId));
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class UpdateWaterMeterStatusCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateWaterMeterStatusCommand, Unit>
{
    public async Task<Unit> Handle(UpdateWaterMeterStatusCommand request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), request.MeterId);

        if (meter.CurrentApartment?.Building != null && !currentUser.HasPropertyAccess(meter.CurrentApartment.Building.PropertyId))
            throw new ForbiddenException("You do not have access to update status for this meter.");

        meter.UpdateStatus(request.Status, currentUser.UserId);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class GetWaterMetersQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetWaterMetersQuery, List<WaterMeterDto>>
{
    public async Task<List<WaterMeterDto>> Handle(GetWaterMetersQuery request, CancellationToken ct)
    {
        var query = db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .Include(m => m.QrCodes)
            .AsNoTracking();

        if (request.PropertyId.HasValue)
        {
            if (!currentUser.HasPropertyAccess(request.PropertyId.Value))
                throw new ForbiddenException("You do not have access to this property's meters.");

            query = query.Where(m => m.CurrentApartment != null && m.CurrentApartment.Building.PropertyId == request.PropertyId.Value);
        }
        else if (currentUser.Role == "Owner")
        {
            var allowed = currentUser.AuthorizedPropertyIds;
            query = query.Where(m => m.CurrentApartment != null && allowed.Contains(m.CurrentApartment.Building.PropertyId));
        }

        if (request.Status.HasValue)
            query = query.Where(m => m.Status == request.Status.Value);

        if (request.Type.HasValue)
            query = query.Where(m => m.Type == request.Type.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim().ToLower();
            query = query.Where(m =>
                m.MeterNumber.ToLower().Contains(s) ||
                (m.SerialNumber != null && m.SerialNumber.ToLower().Contains(s)) ||
                (m.CurrentApartment != null && m.CurrentApartment.UnitNumber.ToLower().Contains(s)));
        }

        var activeTariffs = await db.WaterTariffs
            .Include(t => t.Tiers)
            .Where(t => t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
            .AsNoTracking()
            .ToListAsync(ct);

        var meters = await query
            .OrderBy(m => m.MeterNumber)
            .ToListAsync(ct);

        return meters.Select(m =>
        {
            var apt = m.CurrentApartment;
            var bld = apt?.Building;
            var prop = bld?.Property;
            var activeQr = m.QrCodes.FirstOrDefault(q => q.Status == QrCodeStatus.Active);
            var tariff = WaterMeterHelpers.ResolveEffectiveTariff(m, apt?.Id, prop?.Id, activeTariffs);
            var effectiveRate = WaterMeterHelpers.ResolveDisplayUnitRate(tariff);

            return new WaterMeterDto(
                m.Id,
                m.MeterNumber,
                m.SerialNumber,
                m.Manufacturer,
                m.Model,
                m.Type,
                m.IntegrationType,
                m.Status,
                m.CurrentApartmentId,
                apt?.UnitNumber,
                prop?.Id,
                prop?.Name,
                bld?.Name,
                m.InstallationDate,
                m.LastReading,
                m.LastReadingDate,
                m.Notes,
                activeQr?.PublicToken,
                m.CreatedAt,
                tariff?.Id,
                tariff?.Name,
                effectiveRate,
                tariff?.BaseCharge,
                tariff?.IsTiered);
        }).ToList();
    }
}

public class GetWaterMeterByIdQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetWaterMeterByIdQuery, WaterMeterDetailDto>
{
    public async Task<WaterMeterDetailDto> Handle(GetWaterMeterByIdQuery request, CancellationToken ct)
    {
        var m = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .Include(m => m.QrCodes)
            .Include(m => m.Assignments).ThenInclude(a => a.Apartment)
            .Include(m => m.Readings)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.Id, ct)
            ?? throw new NotFoundException(nameof(Meter), request.Id);

        var prop = m.CurrentApartment?.Building?.Property;
        if (prop != null && !currentUser.HasPropertyAccess(prop.Id))
            throw new ForbiddenException("You do not have access to view this meter.");

        var activeTariffs = await db.WaterTariffs
            .Include(t => t.Tiers)
            .Where(t => t.IsActive && (t.EffectiveTo == null || t.EffectiveTo > DateTime.UtcNow))
            .AsNoTracking()
            .ToListAsync(ct);

        var tariff = WaterMeterHelpers.ResolveEffectiveTariff(m, m.CurrentApartmentId, prop?.Id, activeTariffs);
        var effectiveRate = WaterMeterHelpers.ResolveDisplayUnitRate(tariff);

        var activeQr = m.QrCodes.FirstOrDefault(q => q.Status == QrCodeStatus.Active);

        var assignments = m.Assignments
            .OrderByDescending(a => a.AssignedAt)
            .Select(a => new MeterAssignmentDto(
                a.Id,
                a.ApartmentId,
                a.Apartment?.UnitNumber ?? "Unknown",
                a.AssignedAt,
                a.UnassignedAt,
                a.AssignedBy))
            .ToList();

        var readings = m.Readings
            .OrderByDescending(r => r.ReadAt)
            .Take(10)
            .Select(r => new MeterReadingItemDto(
                r.Id,
                r.ReadingValue,
                r.Source,
                r.ReadAt,
                r.RecordedBy))
            .ToList();

        return new WaterMeterDetailDto(
            m.Id,
            m.MeterNumber,
            m.SerialNumber,
            m.Manufacturer,
            m.Model,
            m.Type,
            m.IntegrationType,
            m.Status,
            m.CurrentApartmentId,
            m.CurrentApartment?.UnitNumber,
            prop?.Id,
            prop?.Name,
            m.CurrentApartment?.Building?.Name,
            m.InstallationDate,
            m.LastReading,
            m.LastReadingDate,
            m.Notes,
            activeQr?.PublicToken,
            assignments,
            readings,
            m.CreatedAt,
            tariff?.Id,
            tariff?.Name,
            effectiveRate,
            tariff?.BaseCharge,
            tariff?.IsTiered);
    }
}

public class GetWaterMeterApartmentsQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetWaterMeterApartmentsQuery, List<WaterApartmentOptionDto>>
{
    public async Task<List<WaterApartmentOptionDto>> Handle(GetWaterMeterApartmentsQuery request, CancellationToken ct)
    {
        var aptQuery = db.Apartments
            .Include(a => a.Building).ThenInclude(b => b.Property)
            .Where(a => !a.IsDeleted && !a.Building.IsDeleted && !a.Building.Property.IsDeleted)
            .AsNoTracking();

        if (request.PropertyId.HasValue)
        {
            if (!currentUser.HasPropertyAccess(request.PropertyId.Value))
                throw new ForbiddenException("You do not have access to this property's apartments.");

            aptQuery = aptQuery.Where(a => a.Building.PropertyId == request.PropertyId.Value);
        }
        else if (currentUser.Role == "Owner")
        {
            var allowed = currentUser.AuthorizedPropertyIds;
            aptQuery = aptQuery.Where(a => allowed.Contains(a.Building.PropertyId));
        }

        var apartments = await aptQuery
            .OrderBy(a => a.Building.Property.Name)
            .ThenBy(a => a.Building.Name)
            .ThenBy(a => a.UnitNumber)
            .ToListAsync(ct);

        var activeMeters = await db.Meters
            .Where(m => m.CurrentApartmentId != null && m.Status == MeterStatus.Active)
            .Select(m => new { m.Id, m.MeterNumber, m.CurrentApartmentId })
            .AsNoTracking()
            .ToListAsync(ct);

        var meterByApt = activeMeters
            .GroupBy(m => m.CurrentApartmentId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        return apartments.Select(a =>
        {
            meterByApt.TryGetValue(a.Id, out var assigned);
            return new WaterApartmentOptionDto(
                a.Id,
                a.Building.PropertyId,
                a.Building.Property.Name,
                a.BuildingId,
                a.Building.Name,
                a.UnitNumber,
                assigned?.Id,
                assigned?.MeterNumber);
        }).ToList();
    }
}

public class GenerateWaterMeterQrCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IQrCodeGeneratorService qrGenerator)
    : IRequestHandler<GenerateWaterMeterQrCommand, MeterStickerDto>
{
    public async Task<MeterStickerDto> Handle(GenerateWaterMeterQrCommand request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), request.MeterId);

        var prop = meter.CurrentApartment?.Building?.Property;
        if (prop != null && !currentUser.HasPropertyAccess(prop.Id))
            throw new ForbiddenException("You do not have permission to generate QR codes for this meter.");

        if (meter.Status != MeterStatus.Active)
            throw new ConflictException($"Meter '{meter.MeterNumber}' must be Active to generate a Scan-to-Pay QR code.");

        var actor = request.PerformedBy ?? currentUser.Email ?? currentUser.UserId ?? "System";

        PaymentProviderConfig? config = null;
        if (request.PaymentProviderConfigId.HasValue)
        {
            config = await db.PaymentProviderConfigs.FirstOrDefaultAsync(p => p.Id == request.PaymentProviderConfigId.Value && p.IsActive, ct)
                ?? throw new NotFoundException(nameof(PaymentProviderConfig), request.PaymentProviderConfigId.Value);

            if (config.PropertyId.HasValue && (prop == null || config.PropertyId.Value != prop.Id))
                throw new ConflictException($"Payment configuration '{config.DisplayName}' is restricted to another property.");
        }
        else
        {
            if (prop != null)
            {
                config = await db.PaymentProviderConfigs
                    .Where(p => p.IsActive && p.PropertyId == prop.Id)
                    .OrderByDescending(p => p.EnvironmentType == EnvironmentType.Production)
                    .ThenBy(p => p.BusinessShortCode == "000000")
                    .ThenByDescending(p => p.CreatedAt)
                    .FirstOrDefaultAsync(ct);
            }

            config ??= await db.PaymentProviderConfigs
                .Where(p => p.IsActive && p.PropertyId == null)
                .OrderByDescending(p => p.EnvironmentType == EnvironmentType.Production)
                .ThenBy(p => p.BusinessShortCode == "000000")
                .ThenByDescending(p => p.CreatedAt)
                .FirstOrDefaultAsync(ct);

            config ??= await db.PaymentProviderConfigs
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.EnvironmentType == EnvironmentType.Production)
                .ThenBy(p => p.BusinessShortCode == "000000")
                .ThenByDescending(p => p.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (config == null)
            {
                config = PaymentProviderConfig.Create(
                    PaymentProviderType.MpesaPaybill,
                    "000000",
                    "Maji Ledger Scan-to-Pay",
                    EnvironmentType.Sandbox,
                    null,
                    actor);
                db.PaymentProviderConfigs.Add(config);
            }
        }

        var existingActive = await db.QrCodeRegistrations
            .Where(q => q.MeterId == meter.Id && q.Status == QrCodeStatus.Active)
            .ToListAsync(ct);

        foreach (var oldQr in existingActive)
        {
            oldQr.Revoke("Regenerated Scan-to-Pay QR code.", actor);
            db.QrCodeAuditLogs.Add(QrCodeAuditLog.Record(
                oldQr.Id, QrCodeAuditEvent.Replaced, actor, "Superseded by newly generated Scan-to-Pay QR."));
        }

        var registration = QrCodeRegistration.Create(meter.Id, config.Id, actor);
        db.QrCodeRegistrations.Add(registration);
        db.QrCodeAuditLogs.Add(QrCodeAuditLog.Record(
            registration.Id, QrCodeAuditEvent.Created, actor, "Generated via Water Ledger Scan-to-Pay."));

        await db.SaveChangesAsync(ct);

        return WaterMeterHelpers.BuildStickerDto(registration, meter, config, request.BaseUrl, qrGenerator);
    }
}

public class GetWaterMeterQrStickerQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IQrCodeGeneratorService qrGenerator)
    : IRequestHandler<GetWaterMeterQrStickerQuery, MeterStickerDto>
{
    public async Task<MeterStickerDto> Handle(GetWaterMeterQrStickerQuery request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null).ThenInclude(b => b != null ? b.Property : null)
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), request.MeterId);

        var prop = meter.CurrentApartment?.Building?.Property;
        if (prop != null && !currentUser.HasPropertyAccess(prop.Id))
            throw new ForbiddenException("You do not have access to this meter's QR sticker.");

        var qr = await db.QrCodeRegistrations
            .Include(q => q.PaymentProviderConfig)
            .FirstOrDefaultAsync(q => q.MeterId == meter.Id && q.Status == QrCodeStatus.Active, ct)
            ?? throw new NotFoundException("Active QrCodeRegistration", request.MeterId);

        return WaterMeterHelpers.BuildStickerDto(qr, meter, qr.PaymentProviderConfig, request.BaseUrl, qrGenerator);
    }
}

public class RevokeWaterMeterQrCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RevokeWaterMeterQrCommand, Unit>
{
    public async Task<Unit> Handle(RevokeWaterMeterQrCommand request, CancellationToken ct)
    {
        var meter = await db.Meters
            .Include(m => m.CurrentApartment).ThenInclude(a => a != null ? a.Building : null)
            .FirstOrDefaultAsync(m => m.Id == request.MeterId, ct)
            ?? throw new NotFoundException(nameof(Meter), request.MeterId);

        if (meter.CurrentApartment?.Building != null && !currentUser.HasPropertyAccess(meter.CurrentApartment.Building.PropertyId))
            throw new ForbiddenException("You do not have permission to revoke QR codes for this meter.");

        var activeQrs = await db.QrCodeRegistrations
            .Where(q => q.MeterId == meter.Id && q.Status == QrCodeStatus.Active)
            .ToListAsync(ct);

        if (activeQrs.Count == 0)
            throw new NotFoundException("Active QrCodeRegistration", request.MeterId);

        var actor = request.PerformedBy ?? currentUser.Email ?? currentUser.UserId ?? "System";
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Revoked by administrator." : request.Reason.Trim();

        foreach (var qr in activeQrs)
        {
            qr.Revoke(reason, actor);
            db.QrCodeAuditLogs.Add(QrCodeAuditLog.Record(qr.Id, QrCodeAuditEvent.Revoked, actor, reason));
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

internal static class WaterMeterHelpers
{
    internal static async Task<Guid?> ResolveOrCreateApartmentIdAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        Guid? apartmentId,
        Guid? propertyId,
        string? propertyName,
        string? buildingName,
        string? unitNumber,
        Guid? excludeMeterId,
        CancellationToken ct)
    {
        Guid? resolvedApartmentId = apartmentId;

        if (resolvedApartmentId.HasValue)
        {
            var apartment = await db.Apartments
                .Include(a => a.Building)
                .FirstOrDefaultAsync(a => a.Id == resolvedApartmentId.Value, ct)
                ?? throw new NotFoundException(nameof(Apartment), resolvedApartmentId.Value);

            if (!currentUser.HasPropertyAccess(apartment.Building.PropertyId))
                throw new ForbiddenException("You do not have permission to assign meters for this property.");
        }
        else if (propertyId.HasValue || !string.IsNullOrWhiteSpace(propertyName) || !string.IsNullOrWhiteSpace(unitNumber))
        {
            var actor = currentUser.Email ?? currentUser.UserId ?? "System";
            Property? prop = null;

            if (propertyId.HasValue)
            {
                prop = await db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId.Value && !p.IsDeleted, ct)
                    ?? throw new NotFoundException(nameof(Property), propertyId.Value);

                if (!currentUser.HasPropertyAccess(prop.Id))
                    throw new ForbiddenException("You do not have permission to access this property.");
            }
            else
            {
                var targetPropName = string.IsNullOrWhiteSpace(propertyName) ? "Main Apartment" : propertyName.Trim();
                prop = await db.Properties
                    .FirstOrDefaultAsync(p => !p.IsDeleted && p.Name.ToLower() == targetPropName.ToLower(), ct);

                if (prop == null)
                {
                    prop = Property.Create(targetPropName, PropertyType.Residential, createdBy: actor);
                    db.Properties.Add(prop);
                    await db.SaveChangesAsync(ct);
                }
                else if (!currentUser.HasPropertyAccess(prop.Id))
                {
                    throw new ForbiddenException("You do not have permission to assign meters to this property.");
                }
            }

            var targetBuildingName = string.IsNullOrWhiteSpace(buildingName) ? "Main Block" : buildingName.Trim();
            var building = await db.Buildings
                .FirstOrDefaultAsync(b => !b.IsDeleted && b.PropertyId == prop.Id && b.Name.ToLower() == targetBuildingName.ToLower(), ct);

            if (building == null)
            {
                building = Building.Create(prop.Id, targetBuildingName, createdBy: actor);
                db.Buildings.Add(building);
                await db.SaveChangesAsync(ct);
            }

            var targetUnitNumber = string.IsNullOrWhiteSpace(unitNumber) ? "House 1" : unitNumber.Trim();
            var apartment = await db.Apartments
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.BuildingId == building.Id && a.UnitNumber.ToLower() == targetUnitNumber.ToLower(), ct);

            if (apartment == null)
            {
                apartment = Apartment.Create(
                    building.Id,
                    targetUnitNumber,
                    propertyId: prop.Id,
                    createdBy: actor);
                db.Apartments.Add(apartment);
                await db.SaveChangesAsync(ct);
            }

            resolvedApartmentId = apartment.Id;
        }

        if (resolvedApartmentId.HasValue)
        {
            var occupied = await db.Meters.AnyAsync(m =>
                (excludeMeterId == null || m.Id != excludeMeterId.Value) &&
                m.CurrentApartmentId == resolvedApartmentId.Value &&
                m.Status == MeterStatus.Active, ct);

            if (occupied)
                throw new ConflictException("The selected house/unit already has another active water meter assigned.");
        }

        return resolvedApartmentId;
    }

    internal static WaterTariff? ResolveEffectiveTariff(
        Meter meter,
        Guid? apartmentId,
        Guid? propertyId,
        IReadOnlyCollection<WaterTariff> activeTariffs)
    {
        if (meter.TariffId.HasValue)
        {
            var overrideTariff = activeTariffs.FirstOrDefault(t => t.Id == meter.TariffId.Value);
            if (overrideTariff != null) return overrideTariff;
        }

        if (apartmentId.HasValue)
        {
            var aptTariff = activeTariffs.FirstOrDefault(t => t.ApartmentId == apartmentId.Value);
            if (aptTariff != null) return aptTariff;
        }

        if (propertyId.HasValue)
        {
            var propTariff = activeTariffs.FirstOrDefault(t => t.PropertyId == propertyId.Value && t.ApartmentId == null);
            if (propTariff != null) return propTariff;
        }

        return activeTariffs.FirstOrDefault(t => t.PropertyId == null && t.ApartmentId == null);
    }

    internal static decimal? ResolveDisplayUnitRate(WaterTariff? tariff)
    {
        if (tariff == null) return null;
        if (!tariff.IsTiered) return tariff.UnitRate;
        return tariff.Tiers.OrderBy(t => t.TierOrder).FirstOrDefault()?.RatePerUnit;
    }

    internal static MeterStickerDto BuildStickerDto(
        QrCodeRegistration qr,
        Meter meter,
        PaymentProviderConfig config,
        string? baseUrl,
        IQrCodeGeneratorService qrGenerator)
    {
        var normalizedBase = string.IsNullOrWhiteSpace(baseUrl)
            ? "https://pay.majiledger.com"
            : baseUrl.TrimEnd('/');
        var paymentUrl = normalizedBase.Contains("pay.majiledger.com", StringComparison.OrdinalIgnoreCase)
            ? $"{normalizedBase}/p/{qr.PublicToken}"
            : $"{normalizedBase}/pay/{qr.PublicToken}";

        var svg = qrGenerator.GenerateSvg(paymentUrl);
        var dataUri = qrGenerator.GenerateDataUriSvg(paymentUrl);

        var apt = meter.CurrentApartment;
        var bld = apt?.Building;
        var prop = bld?.Property;

        return new MeterStickerDto(
            qr.Id,
            qr.PublicToken,
            paymentUrl,
            prop?.Name ?? "Direct Water Meter",
            bld?.Name ?? "Standalone",
            apt?.UnitNumber ?? meter.MeterNumber,
            meter.MaskedIdentifier,
            meter.MeterNumber,
            config.DisplayName,
            config.BusinessShortCode,
            svg,
            dataUri);
    }
}
