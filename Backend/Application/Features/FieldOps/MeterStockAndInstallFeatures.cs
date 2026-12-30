using System.Text.Json;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Application.Features.Verification;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.FieldOps;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record GeotaggedSitePhotoDto(
    string Label,
    string PhotoDataUrl,
    double? Latitude,
    double? Longitude,
    DateTime CapturedAtUtc);

public record MeterStockItemDto(
    Guid Id,
    string SerialNumber,
    string MeterNumber,
    string? Manufacturer,
    string? Model,
    string? SupplierBatch,
    MeterStockStatus Status,
    int WarrantyMonths,
    DateTime PurchasedAtUtc,
    DateTime? WarrantyExpiresAtUtc,
    Guid? AssignedInstallerUserId,
    string? AssignedInstallerName,
    Guid? InstalledPropertyId,
    Guid? InstalledApartmentId,
    DateTime? InstalledAtUtc,
    string? FaultReason,
    string? ReplacedBySerialNumber);

public record InstallUnitRowDto(
    Guid ApartmentId,
    string UnitNumber,
    bool IsOccupied,
    string? AssignedMeterNumber);

public record FieldInstallJobDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    string? County,
    string? Town,
    double? PropertyLatitude,
    double? PropertyLongitude,
    int PropertyVerificationLevel,
    Guid? SalesLeadId,
    Guid? AccountId,
    Guid AssignedAgentUserId,
    string AssignedAgentName,
    DateTime? ScheduledVisitUtc,
    InstallJobStatus Status,
    bool PinConfirmed,
    double? ConfirmedLatitude,
    double? ConfirmedLongitude,
    DateTime? PinConfirmedAtUtc,
    bool UnitCheckCompleted,
    int VerifiedUnitCount,
    bool DigitalAgreementSigned,
    WaterCommissionModel AgreementCommissionModel,
    decimal AgreementCommissionRateValue,
    string? AgreementSignerName,
    string? AgreementReference,
    DateTime? AgreementSignedAtUtc,
    bool ProofOfRightUploaded,
    string? ProofDocumentTitle,
    List<GeotaggedSitePhotoDto> GeotaggedPhotos,
    int MetersInstalledCount,
    DateTime? CompletedAtUtc,
    List<InstallUnitRowDto> Units);

public record FieldAgentOptionDto(
    Guid UserId,
    string FullName,
    string Email,
    string PhoneNumber);

public record FieldInstallWorkbenchDto(
    List<FieldInstallJobDto> Jobs,
    List<PropertyBriefOptionDto> Properties,
    List<FieldAgentOptionDto> Installers,
    List<MeterStockItemDto> AvailableStock);

public record MeterStockOverviewDto(
    int TotalCount,
    int InStoreCount,
    int AssignedCount,
    int InstalledCount,
    int FaultyOrReplacedCount,
    List<MeterStockItemDto> Items,
    List<FieldAgentOptionDto> Installers);

// ── Commands & Queries ────────────────────────────────────────────────────────

public record MeterStockBatchRowInput(
    string SerialNumber,
    string? MeterNumber = null);

public record ReceiveMeterStockBatchCommand(
    List<MeterStockBatchRowInput> Rows,
    int WarrantyMonths = 24,
    string? Manufacturer = null,
    string? Model = null,
    string? SupplierBatch = null) : IRequest<List<MeterStockItemDto>>;

public record AssignMeterStockToInstallerCommand(
    List<Guid> StockItemIds,
    Guid InstallerUserId,
    Guid? InstallJobId = null) : IRequest<int>;

public record ReportFaultAndReplaceMeterCommand(
    Guid FaultyStockItemId,
    string FaultReason,
    Guid? ReplacementStockItemId = null) : IRequest<MeterStockItemDto>;

public record GetMeterStockOverviewQuery(
    MeterStockStatus? Status = null,
    string? Search = null) : IRequest<MeterStockOverviewDto>;

public record GetFieldInstallWorkbenchQuery(Guid? PropertyId = null) : IRequest<FieldInstallWorkbenchDto>;

public record ScheduleFieldInstallJobCommand(
    Guid PropertyId,
    Guid? AssignedAgentUserId,
    DateTime? ScheduledVisitUtc,
    Guid? SalesLeadId = null) : IRequest<FieldInstallJobDto>;

public record ConfirmInstallPinCommand(
    Guid JobId,
    double Latitude,
    double Longitude) : IRequest<FieldInstallJobDto>;

public record GeotaggedSitePhotoInput(
    string Label,
    string PhotoDataUrl,
    double? Latitude,
    double? Longitude,
    DateTime? CapturedAtUtc = null);

public record AddInstallGeotaggedPhotosCommand(
    Guid JobId,
    List<GeotaggedSitePhotoInput> Photos) : IRequest<FieldInstallJobDto>;

public record ConfirmInstallUnitCheckCommand(
    Guid JobId,
    int VerifiedUnitCount,
    List<string>? MissingUnitLabels = null) : IRequest<FieldInstallJobDto>;

public record SignInstallDigitalAgreementCommand(
    Guid JobId,
    WaterCommissionModel CommissionModel,
    decimal CommissionRateValue,
    string SignerName,
    string? AgreementReference = null) : IRequest<FieldInstallJobDto>;

public record UploadInstallProofOfRightCommand(
    Guid JobId,
    string DocumentTitle,
    string FileName,
    string FileDataUrl) : IRequest<FieldInstallJobDto>;

public record UnitMeterScanInput(
    Guid ApartmentId,
    string SerialNumber,
    string? MeterNumber = null);

public record ScanAndInstallMetersCommand(
    Guid JobId,
    List<UnitMeterScanInput> Scans) : IRequest<FieldInstallJobDto>;

public record CompleteFieldInstallJobCommand(
    Guid JobId,
    string? CompletionNotes = null) : IRequest<FieldInstallJobDto>;

// ── Shared Mapper ─────────────────────────────────────────────────────────────

internal static class FieldOpsMapper
{
    public static MeterStockItemDto ToStockDto(MeterStockItem s) => new(
        s.Id, s.SerialNumber, s.MeterNumber, s.Manufacturer, s.Model, s.SupplierBatch,
        s.Status, s.WarrantyMonths, s.PurchasedAtUtc, s.WarrantyExpiresAtUtc,
        s.AssignedInstallerUserId, s.AssignedInstallerName,
        s.InstalledPropertyId, s.InstalledApartmentId, s.InstalledAtUtc,
        s.FaultReason, s.ReplacedBySerialNumber);

    public static async Task<FieldInstallJobDto> ToJobDtoAsync(IApplicationDbContext db, FieldInstallJob j, CancellationToken ct)
    {
        var prop = await db.Properties.AsNoTracking().FirstAsync(p => p.Id == j.PropertyId, ct);
        var units = await db.Apartments.AsNoTracking()
            .Where(a => a.PropertyId == j.PropertyId && !a.IsArchived && !a.IsDeleted)
            .OrderBy(a => a.UnitNumber)
            .Select(a => new InstallUnitRowDto(a.Id, a.UnitNumber, a.IsOccupied, a.AssignedMeterNumberPreview))
            .ToListAsync(ct);

        var photos = new List<GeotaggedSitePhotoDto>();
        if (!string.IsNullOrWhiteSpace(j.GeotaggedPhotosJson))
        {
            try { photos = JsonSerializer.Deserialize<List<GeotaggedSitePhotoDto>>(j.GeotaggedPhotosJson) ?? []; }
            catch { }
        }

        return new FieldInstallJobDto(
            j.Id, j.PropertyId, prop.Name, prop.County, prop.Town, prop.Latitude, prop.Longitude,
            prop.VerificationLevel, j.SalesLeadId, j.AccountId, j.AssignedAgentUserId, j.AssignedAgentName,
            j.ScheduledVisitUtc, j.Status, j.PinConfirmed, j.ConfirmedLatitude, j.ConfirmedLongitude,
            j.PinConfirmedAtUtc, j.UnitCheckCompleted, j.VerifiedUnitCount, j.DigitalAgreementSigned,
            j.AgreementCommissionModel, j.AgreementCommissionRateValue, j.AgreementSignerName,
            j.AgreementReference, j.AgreementSignedAtUtc, j.ProofOfRightUploaded, j.ProofDocumentTitle,
            photos, j.MetersInstalledCount, j.CompletedAtUtc, units);
    }

    public static void EnsureCanOperateFieldOps(ICurrentUserService currentUser)
    {
        if (currentUser.IsInRole("Admin") || currentUser.IsInRole("SalesLead") ||
            currentUser.IsInRole("SalesAgent") || currentUser.IsInRole("FieldAgent") ||
            currentUser.IsInRole("Staff"))
            return;

        throw new ForbiddenException("Field Agent, Sales Lead, or Admin role required for meter installation and stock operations.");
    }
}

// ── Meter Stock Handlers (Step 3B) ────────────────────────────────────────────

public class GetMeterStockOverviewHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMeterStockOverviewQuery, MeterStockOverviewDto>
{
    public async Task<MeterStockOverviewDto> Handle(GetMeterStockOverviewQuery request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);

        var all = await db.MeterStockItems.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var filtered = all.AsEnumerable();
        if (request.Status.HasValue)
            filtered = filtered.Where(x => x.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            filtered = filtered.Where(x =>
                x.SerialNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.MeterNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (x.AssignedInstallerName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var installers = await db.ApplicationUsers.AsNoTracking()
            .Where(u => u.IsActive && (u.Role == UserRole.FieldAgent || u.Role == UserRole.SalesAgent || u.Role == UserRole.SalesLead || u.Role == UserRole.Admin))
            .OrderBy(u => u.FullName)
            .Select(u => new FieldAgentOptionDto(u.Id, u.FullName, u.Email, u.PhoneNumber))
            .ToListAsync(ct);

        return new MeterStockOverviewDto(
            all.Count,
            all.Count(x => x.Status == MeterStockStatus.InStore),
            all.Count(x => x.Status == MeterStockStatus.Assigned),
            all.Count(x => x.Status == MeterStockStatus.Installed),
            all.Count(x => x.Status is MeterStockStatus.Faulty or MeterStockStatus.Replaced),
            filtered.Take(200).Select(FieldOpsMapper.ToStockDto).ToList(),
            installers);
    }
}

public class ReceiveMeterStockBatchHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ReceiveMeterStockBatchCommand, List<MeterStockItemDto>>
{
    public async Task<List<MeterStockItemDto>> Handle(ReceiveMeterStockBatchCommand request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);
        if (request.Rows.Count == 0)
            throw new ValidationException("Provide at least one meter serial number.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "Inventory";
        var existingSerials = (await db.MeterStockItems.AsNoTracking()
            .Select(s => s.SerialNumber)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var created = new List<MeterStockItem>();
        foreach (var row in request.Rows)
        {
            if (string.IsNullOrWhiteSpace(row.SerialNumber)) continue;
            var cleanSerial = row.SerialNumber.Trim().ToUpperInvariant();
            if (existingSerials.Contains(cleanSerial)) continue;

            var item = MeterStockItem.ReceiveIntoStore(
                cleanSerial,
                row.MeterNumber ?? cleanSerial,
                request.Manufacturer,
                request.Model,
                request.SupplierBatch,
                request.WarrantyMonths,
                DateTime.UtcNow,
                actor);
            db.MeterStockItems.Add(item);
            existingSerials.Add(cleanSerial);
            created.Add(item);
        }

        await db.SaveChangesAsync(ct);
        return created.Select(FieldOpsMapper.ToStockDto).ToList();
    }
}

public class AssignMeterStockToInstallerHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<AssignMeterStockToInstallerCommand, int>
{
    public async Task<int> Handle(AssignMeterStockToInstallerCommand request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);
        var installer = await db.ApplicationUsers.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.InstallerUserId, ct)
            ?? throw new NotFoundException(nameof(ApplicationUser), request.InstallerUserId);

        var items = await db.MeterStockItems
            .Where(s => request.StockItemIds.Contains(s.Id))
            .ToListAsync(ct);

        var actor = currentUser.Email ?? currentUser.UserId ?? "Lead";
        var count = 0;
        foreach (var item in items)
        {
            item.AssignToInstaller(installer.Id, installer.FullName, request.InstallJobId, actor);
            count++;
        }

        await db.SaveChangesAsync(ct);
        return count;
    }
}

public class ReportFaultAndReplaceMeterHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ReportFaultAndReplaceMeterCommand, MeterStockItemDto>
{
    public async Task<MeterStockItemDto> Handle(ReportFaultAndReplaceMeterCommand request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);
        var faulty = await db.MeterStockItems.FirstOrDefaultAsync(s => s.Id == request.FaultyStockItemId, ct)
            ?? throw new NotFoundException(nameof(MeterStockItem), request.FaultyStockItemId);

        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        MeterStockItem? replacement = null;

        if (request.ReplacementStockItemId.HasValue)
        {
            replacement = await db.MeterStockItems.FirstOrDefaultAsync(s => s.Id == request.ReplacementStockItemId.Value, ct)
                ?? throw new NotFoundException(nameof(MeterStockItem), request.ReplacementStockItemId.Value);

            if (replacement.Status is not (MeterStockStatus.InStore or MeterStockStatus.Assigned))
                throw new ConflictException($"Replacement meter '{replacement.SerialNumber}' must be InStore or Assigned.");
        }

        faulty.ReportFaultAndMarkReplaced(request.FaultReason, replacement?.SerialNumber, actor);

        if (faulty.LinkedMeterId.HasValue)
        {
            var oldMeter = await db.Meters.FirstOrDefaultAsync(m => m.Id == faulty.LinkedMeterId.Value, ct);
            oldMeter?.UpdateStatus(MeterStatus.Faulty, actor);
            oldMeter?.UnassignFromApartment(actor);
        }

        if (replacement != null && faulty.InstalledPropertyId.HasValue && faulty.InstalledApartmentId.HasValue)
        {
            var propId = faulty.InstalledPropertyId.Value;
            var aptId = faulty.InstalledApartmentId.Value;

            // Close old assignment and reassign replacement meter on the same unit seamlessly
            var activeAssignments = await db.MeterAssignments
                .Where(ma => ma.ApartmentId == aptId && ma.UnassignedAt == null)
                .ToListAsync(ct);
            foreach (var ma in activeAssignments) ma.Close();

            var newMeter = await db.Meters.FirstOrDefaultAsync(m => m.MeterNumber == replacement.MeterNumber, ct);
            if (newMeter == null)
            {
                newMeter = Meter.Create(
                    replacement.MeterNumber,
                    MeterType.Prepaid,
                    replacement.SerialNumber,
                    aptId,
                    actor,
                    replacement.Manufacturer,
                    replacement.Model);
                db.Meters.Add(newMeter);
                await db.SaveChangesAsync(ct);
            }
            else
            {
                newMeter.UpdateStatus(MeterStatus.Active, actor);
                newMeter.AssignToApartment(aptId, actor);
            }

            db.MeterAssignments.Add(MeterAssignment.Create(newMeter.Id, aptId, actor));
            replacement.MarkInstalled(propId, aptId, newMeter.Id, actor);

            var apt = await db.Apartments.FirstOrDefaultAsync(a => a.Id == aptId, ct);
            apt?.SetAssignedMeterPreview(replacement.MeterNumber, actor);

            db.PropertyActivities.Add(PropertyActivity.Log(
                propId, null, "MeterReplaced",
                $"Replaced faulty meter {faulty.SerialNumber} with {replacement.SerialNumber} on unit {apt?.UnitNumber ?? aptId.ToString()} ({request.FaultReason})",
                actor));
        }

        await db.SaveChangesAsync(ct);
        return FieldOpsMapper.ToStockDto(faulty);
    }
}

// ── Field-Agent Install Handlers (Step 3A) ────────────────────────────────────

public class GetFieldInstallWorkbenchHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetFieldInstallWorkbenchQuery, FieldInstallWorkbenchDto>
{
    public async Task<FieldInstallWorkbenchDto> Handle(GetFieldInstallWorkbenchQuery request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);

        var jobQuery = db.FieldInstallJobs.AsNoTracking().AsQueryable();
        if (request.PropertyId.HasValue)
            jobQuery = jobQuery.Where(j => j.PropertyId == request.PropertyId.Value);

        if (currentUser.IsInRole("FieldAgent") && Guid.TryParse(currentUser.UserId, out var agentUid))
            jobQuery = jobQuery.Where(j => j.AssignedAgentUserId == agentUid);

        var jobs = await jobQuery.OrderByDescending(j => j.CreatedAt).Take(50).ToListAsync(ct);
        var jobDtos = new List<FieldInstallJobDto>();
        foreach (var j in jobs)
            jobDtos.Add(await FieldOpsMapper.ToJobDtoAsync(db, j, ct));

        var props = await db.Properties.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .Select(p => new PropertyBriefOptionDto(p.Id, p.Name, p.SetupStatus, p.VerificationLevel))
            .ToListAsync(ct);

        var installers = await db.ApplicationUsers.AsNoTracking()
            .Where(u => u.IsActive && (u.Role == UserRole.FieldAgent || u.Role == UserRole.SalesAgent || u.Role == UserRole.SalesLead || u.Role == UserRole.Admin))
            .OrderBy(u => u.FullName)
            .Select(u => new FieldAgentOptionDto(u.Id, u.FullName, u.Email, u.PhoneNumber))
            .ToListAsync(ct);

        var stock = await db.MeterStockItems.AsNoTracking()
            .Where(s => s.Status == MeterStockStatus.InStore || s.Status == MeterStockStatus.Assigned)
            .OrderBy(s => s.SerialNumber)
            .Take(200)
            .ToListAsync(ct);

        return new FieldInstallWorkbenchDto(
            jobDtos,
            props,
            installers,
            stock.Select(FieldOpsMapper.ToStockDto).ToList());
    }
}

public class ScheduleFieldInstallJobHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ScheduleFieldInstallJobCommand, FieldInstallJobDto>
{
    public async Task<FieldInstallJobDto> Handle(ScheduleFieldInstallJobCommand request, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);
        var prop = await db.Properties.FirstOrDefaultAsync(p => p.Id == request.PropertyId, ct)
            ?? throw new NotFoundException(nameof(Property), request.PropertyId);

        Guid agentId;
        string agentName;
        if (request.AssignedAgentUserId.HasValue)
        {
            var u = await db.ApplicationUsers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.AssignedAgentUserId.Value, ct)
                ?? throw new NotFoundException(nameof(ApplicationUser), request.AssignedAgentUserId.Value);
            agentId = u.Id;
            agentName = u.FullName;
        }
        else
        {
            agentId = Guid.TryParse(currentUser.UserId, out var g) ? g : Guid.Empty;
            agentName = currentUser.Email ?? "Field Installer";
        }

        var job = FieldInstallJob.Create(
            prop.Id, request.SalesLeadId, prop.AccountId,
            agentId, agentName, request.ScheduledVisitUtc, currentUser.Email ?? "Lead");
        db.FieldInstallJobs.Add(job);
        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "FieldInstallScheduled",
            $"Field meter install scheduled for {prop.Name} (Agent: {agentName})", currentUser.Email ?? "Lead"));
        await db.SaveChangesAsync(ct);

        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }
}

public class FieldInstallStepHandlers(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ConfirmInstallPinCommand, FieldInstallJobDto>,
      IRequestHandler<AddInstallGeotaggedPhotosCommand, FieldInstallJobDto>,
      IRequestHandler<ConfirmInstallUnitCheckCommand, FieldInstallJobDto>,
      IRequestHandler<SignInstallDigitalAgreementCommand, FieldInstallJobDto>,
      IRequestHandler<UploadInstallProofOfRightCommand, FieldInstallJobDto>,
      IRequestHandler<ScanAndInstallMetersCommand, FieldInstallJobDto>,
      IRequestHandler<CompleteFieldInstallJobCommand, FieldInstallJobDto>
{
    private async Task<FieldInstallJob> LoadJobAsync(Guid jobId, CancellationToken ct)
    {
        FieldOpsMapper.EnsureCanOperateFieldOps(currentUser);
        return await db.FieldInstallJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new NotFoundException(nameof(FieldInstallJob), jobId);
    }

    public async Task<FieldInstallJobDto> Handle(ConfirmInstallPinCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        job.ConfirmPin(request.Latitude, request.Longitude, actor);

        var prop = await db.Properties.FirstAsync(p => p.Id == job.PropertyId, ct);
        prop.UpdateCoordinates(request.Latitude, request.Longitude, actor);

        await db.SaveChangesAsync(ct);
        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(AddInstallGeotaggedPhotosCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";

        var existing = new List<GeotaggedSitePhotoDto>();
        if (!string.IsNullOrWhiteSpace(job.GeotaggedPhotosJson))
        {
            try { existing = JsonSerializer.Deserialize<List<GeotaggedSitePhotoDto>>(job.GeotaggedPhotosJson) ?? []; }
            catch { }
        }

        foreach (var p in request.Photos)
        {
            if (string.IsNullOrWhiteSpace(p.PhotoDataUrl)) continue;
            existing.Add(new GeotaggedSitePhotoDto(
                string.IsNullOrWhiteSpace(p.Label) ? "Site Photo" : p.Label.Trim(),
                p.PhotoDataUrl,
                p.Latitude ?? job.ConfirmedLatitude,
                p.Longitude ?? job.ConfirmedLongitude,
                p.CapturedAtUtc ?? DateTime.UtcNow));
        }

        job.UpdateGeotaggedPhotos(JsonSerializer.Serialize(existing), actor);
        await db.SaveChangesAsync(ct);
        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(ConfirmInstallUnitCheckCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";

        if (request.MissingUnitLabels is { Count: > 0 })
        {
            var building = await db.Buildings.FirstOrDefaultAsync(b => b.PropertyId == job.PropertyId, ct);
            if (building == null)
            {
                building = Building.Create(job.PropertyId, "Main Block");
                db.Buildings.Add(building);
                await db.SaveChangesAsync(ct);
            }

            var existingLabels = (await db.Apartments.AsNoTracking()
                .Where(a => a.PropertyId == job.PropertyId && !a.IsDeleted)
                .Select(a => a.UnitNumber)
                .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var rawLabel in request.MissingUnitLabels)
            {
                var label = rawLabel.Trim();
                if (string.IsNullOrWhiteSpace(label) || existingLabels.Contains(label)) continue;
                db.Apartments.Add(Apartment.Create(building.Id, label, propertyId: job.PropertyId, createdBy: actor));
                existingLabels.Add(label);
            }
        }

        job.ConfirmUnitCheck(request.VerifiedUnitCount, actor);
        await db.SaveChangesAsync(ct);
        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(SignInstallDigitalAgreementCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        if (string.IsNullOrWhiteSpace(request.SignerName))
            throw new ValidationException("Landlord or property manager signer name is required.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        var agRef = string.IsNullOrWhiteSpace(request.AgreementReference)
            ? $"AGR-{job.PropertyId.ToString("N")[..6].ToUpperInvariant()}"
            : request.AgreementReference.Trim();

        job.SignDigitalAgreement(request.CommissionModel, request.CommissionRateValue, request.SignerName, agRef, actor);

        // Sync agreed water commission directly onto PropertyPaymentSetting
        var prop = await db.Properties.FirstAsync(p => p.Id == job.PropertyId, ct);
        var setting = await PaymentSettingMapper.EnsureSettingAsync(db, prop, ct);
        setting.UpdateWaterCommission(request.CommissionModel, request.CommissionRateValue, job.AgreementReference, actor);

        if (job.SalesLeadId.HasValue)
        {
            var lead = await db.SalesLeads.FirstOrDefaultAsync(l => l.Id == job.SalesLeadId.Value, ct);
            if (lead != null && lead.Stage < SalesLeadStage.AgreementSigned && lead.Stage != SalesLeadStage.Lost)
                lead.MoveToStage(SalesLeadStage.AgreementSigned, null, null, $"Digital agreement {job.AgreementReference} signed by {request.SignerName}", actor);
        }

        await db.SaveChangesAsync(ct);
        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(UploadInstallProofOfRightCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        var prop = await db.Properties.FirstAsync(p => p.Id == job.PropertyId, ct);
        var acctId = prop.AccountId ?? job.AccountId ?? Guid.Empty;

        var (cipher, nonce, tag) = VaultCryptoHelper.Encrypt(request.FileDataUrl);
        var vaultDoc = EncryptedVerificationDocument.Create(
            acctId, prop.Id, null, VerificationDocType.TitleDeed,
            request.DocumentTitle, request.FileName, "application/octet-stream",
            cipher, nonce, tag, 2555, actor);
        db.EncryptedVerificationDocuments.Add(vaultDoc);

        var verState = await VerificationAndFraudEngine.EnsureStateAsync(db, prop, actor, ct);
        verState.AttachProofDocument(vaultDoc.Id, autoApprove: true, actor);

        job.AttachProofOfRight(vaultDoc.Id, $"{request.DocumentTitle.Trim()} ({request.FileName.Trim()})", actor);

        db.PropertyActivities.Add(PropertyActivity.Log(
            job.PropertyId, job.AccountId, "ProofOfRightUploaded",
            $"Encrypted and attached proof-of-right document: {request.DocumentTitle} ({request.FileName})", actor));
        await db.SaveChangesAsync(ct);
        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(ScanAndInstallMetersCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        if (request.Scans.Count == 0)
            throw new ValidationException("Scan or enter at least one meter serial number.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        var prop = await db.Properties.Include(p => p.Tariffs).FirstAsync(p => p.Id == job.PropertyId, ct);
        var defaultTariff = prop.Tariffs.FirstOrDefault(t => t.IsActive)
            ?? await db.WaterTariffs.FirstOrDefaultAsync(t => t.PropertyId == prop.Id && t.IsActive, ct);

        int installedNow = 0;

        foreach (var scan in request.Scans)
        {
            if (string.IsNullOrWhiteSpace(scan.SerialNumber)) continue;
            var cleanSerial = scan.SerialNumber.Trim().ToUpperInvariant();
            var meterNo = string.IsNullOrWhiteSpace(scan.MeterNumber) ? cleanSerial : scan.MeterNumber.Trim();

            var apt = await db.Apartments.FirstOrDefaultAsync(a => a.Id == scan.ApartmentId && a.PropertyId == job.PropertyId, ct)
                ?? throw new NotFoundException(nameof(Apartment), scan.ApartmentId);

            // Reconcile stock item (create if pre-provisioned serial scanned directly on site, or mark InStore/Assigned as Installed)
            var stock = await db.MeterStockItems.FirstOrDefaultAsync(s => s.SerialNumber == cleanSerial, ct);
            if (stock == null)
            {
                stock = MeterStockItem.ReceiveIntoStore(cleanSerial, meterNo, "SpaceKC STS", "Prepaid Smart Water", "FIELD-SCAN", 24, DateTime.UtcNow, actor);
                db.MeterStockItems.Add(stock);
            }
            else if (stock.Status == MeterStockStatus.Installed && stock.InstalledApartmentId != apt.Id)
            {
                throw new ConflictException($"Meter serial '{cleanSerial}' is already installed on another unit.");
            }

            // Close any previous MeterAssignments on unit
            var oldAssignments = await db.MeterAssignments
                .Where(ma => ma.ApartmentId == apt.Id && ma.UnassignedAt == null)
                .ToListAsync(ct);
            foreach (var old in oldAssignments) old.Close();

            var meter = await db.Meters.FirstOrDefaultAsync(m => m.MeterNumber == meterNo, ct);
            if (meter == null)
            {
                meter = Meter.Create(meterNo, MeterType.Prepaid, cleanSerial, apt.Id, actor, stock.Manufacturer, stock.Model);
                if (defaultTariff != null) meter.SetTariff(defaultTariff.Id, actor);
                db.Meters.Add(meter);
                await db.SaveChangesAsync(ct);
            }
            else
            {
                meter.UpdateStatus(MeterStatus.Active, actor);
                meter.AssignToApartment(apt.Id, actor);
            }

            db.MeterAssignments.Add(MeterAssignment.Create(meter.Id, apt.Id, actor));
            stock.MarkInstalled(job.PropertyId, apt.Id, meter.Id, actor);
            apt.SetAssignedMeterPreview(meterNo, actor);
            installedNow++;
        }

        job.RecordMetersInstalled(installedNow, actor);
        db.PropertyActivities.Add(PropertyActivity.Log(
            job.PropertyId, job.AccountId, "MetersInstalled",
            $"Field agent installed {installedNow} prepaid water meter(s) on site.", actor));
        await db.SaveChangesAsync(ct);

        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }

    public async Task<FieldInstallJobDto> Handle(CompleteFieldInstallJobCommand request, CancellationToken ct)
    {
        var job = await LoadJobAsync(request.JobId, ct);
        if (!job.PinConfirmed)
            throw new ValidationException("Confirm building GPS pin before completing the site installation.");

        var actor = currentUser.Email ?? currentUser.UserId ?? "FieldAgent";
        job.CompleteAndGoLive(request.CompletionNotes, actor);

        var prop = await db.Properties.FirstAsync(p => p.Id == job.PropertyId, ct);
        prop.SetVerificationLevel(Math.Max(2, prop.VerificationLevel), actor);
        prop.SetSetupStatus(PropertySetupStatus.Active, actor);
        prop.MarkChecklistProgress(propertyConfirmed: true, unitsAdded: true, updatedBy: actor);

        if (prop.AccountId.HasValue)
        {
            var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == prop.AccountId.Value, ct);
            account?.UpgradeToMajiLedgerMeters(actor); // Removes the 100-unit free limit!
        }

        if (job.SalesLeadId.HasValue)
        {
            var lead = await db.SalesLeads.FirstOrDefaultAsync(l => l.Id == job.SalesLeadId.Value, ct);
            lead?.MoveToStage(SalesLeadStage.Live, null, null, $"Meters installed live by {job.AssignedAgentName}", actor);
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id, prop.AccountId, "PropertyLiveVerificationLevel2",
            $"Site installation completed ({job.MetersInstalledCount} meters). Property moved to Verification Level {prop.VerificationLevel} and 100-unit limit lifted.",
            actor));
        await db.SaveChangesAsync(ct);

        return await FieldOpsMapper.ToJobDtoAsync(db, job, ct);
    }
}
