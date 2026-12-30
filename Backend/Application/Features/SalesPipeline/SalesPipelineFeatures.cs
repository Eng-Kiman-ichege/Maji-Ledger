using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace MajiLedger.Application.Features.SalesPipeline;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record SalesLeadItemDto(
    Guid Id,
    string LeadCode,
    string PropertyName,
    string ContactName,
    string ContactPhoneE164,
    string? ContactEmail,
    string? County,
    string? SubCounty,
    string? Area,
    double? Latitude,
    double? Longitude,
    int EstimatedUnits,
    SalesLeadSource Source,
    SalesLeadStage Stage,
    string? LostReason,
    Guid? AssignedAgentUserId,
    string? AssignedAgentName,
    DateTime FirstContactDueUtc,
    DateTime? FirstContactedAtUtc,
    bool IsOverdueSla,
    DateTime? NextFollowUpUtc,
    bool IsFollowUpDue,
    string? LoiDocumentName,
    string? AgreementDocumentName,
    bool IsCaretakerReferral,
    string? Notes,
    DateTime CreatedAtUtc);

public record PipelineStageStatDto(
    SalesLeadStage Stage,
    string Label,
    int LeadCount,
    int TotalUnits);

public record LeadSourceStatDto(
    SalesLeadSource Source,
    string Label,
    int LeadCount,
    int TotalUnits);

public record LeadAreaStatDto(
    string AreaLabel,
    string? County,
    int LeadCount,
    int TotalUnits,
    double? AvgLatitude,
    double? AvgLongitude);

public record CaretakerReferralItemDto(
    Guid ReferralId,
    Guid PropertyId,
    string PropertyName,
    string CaretakerName,
    string LandlordName,
    string LandlordPhoneE164,
    CaretakerReferralStatus Status,
    decimal RewardAmountKes,
    DateTime CreatedAtUtc,
    DateTime? AcceptedAtUtc);

public record SalesAgentSummaryDto(
    Guid UserId,
    string FullName,
    string Email,
    string PhoneNumber,
    UserRole Role,
    string CountiesCsv);

public record AgentLeaderboardItemDto(
    Guid AgentUserId,
    string AgentName,
    UserRole Role,
    int TotalAssignedLeads,
    int LoiOrBeyondCount,
    int LiveCount,
    int CommittedUnits,
    int LiveUnits,
    int OverdueSlaCount);

public record SalesDashboardDto(
    int PilotTargetUnits,
    int TotalLeads,
    int PipelineUnits,
    int CommittedUnits,
    int LiveUnits,
    double PilotProgressPct,
    double LeadToLoiPct,
    double LoiToLivePct,
    int OverdueSlaCount,
    int FollowUpsDueCount,
    List<PipelineStageStatDto> PipelineByStage,
    List<LeadSourceStatDto> LeadsBySource,
    List<LeadAreaStatDto> LeadsByArea,
    List<SalesLeadItemDto> FollowUpsDue,
    List<SalesLeadItemDto> Leads,
    List<SalesAgentSummaryDto> SalesTeam,
    List<CaretakerReferralItemDto> CaretakerReferrals,
    List<AgentLeaderboardItemDto> Leaderboard);

public record SalesLeadDocumentDto(
    Guid LeadId,
    string DocumentKind,
    string FileName,
    string DataUrl);

// ── Queries & Commands ────────────────────────────────────────────────────────

public record GetSalesDashboardQuery(
    SalesLeadStage? Stage = null,
    SalesLeadSource? Source = null,
    string? Search = null,
    Guid? AssignedAgentUserId = null) : IRequest<SalesDashboardDto>;

public record CreateSalesLeadCommand(
    string PropertyName,
    string ContactName,
    string ContactPhone,
    int EstimatedUnits,
    SalesLeadSource Source,
    string? ContactEmail = null,
    string? County = null,
    string? SubCounty = null,
    string? Area = null,
    double? Latitude = null,
    double? Longitude = null,
    Guid? AssignedAgentUserId = null,
    bool IsCaretakerReferral = false,
    string? Notes = null) : IRequest<SalesLeadItemDto>;

public record UpdateSalesLeadStageCommand(
    Guid LeadId,
    SalesLeadStage Stage,
    string? LostReason = null,
    DateTime? NextFollowUpUtc = null,
    Guid? AssignedAgentUserId = null,
    string? Notes = null) : IRequest<SalesLeadItemDto>;

public record UploadSalesLeadDocumentCommand(
    Guid LeadId,
    string DocumentKind, // "LOI" | "Agreement"
    string FileName,
    string DataUrl) : IRequest<SalesLeadItemDto>;

public record GetSalesLeadDocumentQuery(Guid LeadId, string DocumentKind) : IRequest<SalesLeadDocumentDto>;

public record SaveAgentTerritoryCommand(Guid UserId, string CountiesCsv) : IRequest<Unit>;

public record MarkCaretakerReferralPaidCommand(Guid ReferralId) : IRequest<Unit>;

// ── Assignment Helper ─────────────────────────────────────────────────────────

public static class SalesAssignmentHelper
{
    public static async Task<Guid?> ResolveAgentAsync(
        IApplicationDbContext db,
        string? county,
        CancellationToken ct)
    {
        var agents = await db.ApplicationUsers
            .AsNoTracking()
            .Where(u => u.IsActive && (u.Role == UserRole.SalesAgent || u.Role == UserRole.SalesLead || u.Role == UserRole.FieldAgent))
            .OrderBy(u => u.CreatedAt)
            .Select(u => new { u.Id, u.Role })
            .ToListAsync(ct);

        if (agents.Count == 0)
            return null;

        // 1. Check area/county territory mappings stored in SystemSettings ("SalesArea:<UserId>")
        if (!string.IsNullOrWhiteSpace(county))
        {
            var areaSettings = await db.SystemSettings
                .AsNoTracking()
                .Where(s => s.Key.StartsWith("SalesArea:"))
                .ToListAsync(ct);

            var matchedAgentIds = new HashSet<Guid>();
            var normCounty = county.Trim().ToLowerInvariant();
            foreach (var s in areaSettings)
            {
                var idPart = s.Key["SalesArea:".Length..];
                if (Guid.TryParse(idPart, out var uid) &&
                    agents.Any(a => a.Id == uid) &&
                    s.Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                           .Any(c => c.Trim().Equals(normCounty, StringComparison.OrdinalIgnoreCase) ||
                                     normCounty.Contains(c.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    matchedAgentIds.Add(uid);
                }
            }

            if (matchedAgentIds.Count > 0)
            {
                var counts = await db.SalesLeads.AsNoTracking()
                    .Where(l => l.AssignedAgentUserId != null && matchedAgentIds.Contains(l.AssignedAgentUserId.Value) && l.Stage != SalesLeadStage.Lost)
                    .GroupBy(l => l.AssignedAgentUserId!.Value)
                    .Select(g => new { AgentId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.AgentId, x => x.Count, ct);

                return matchedAgentIds
                    .OrderBy(id => counts.TryGetValue(id, out var c) ? c : 0)
                    .First();
            }
        }

        // 2. Round-robin least-loaded active agent
        var allCounts = await db.SalesLeads.AsNoTracking()
            .Where(l => l.AssignedAgentUserId != null && l.Stage != SalesLeadStage.Lost)
            .GroupBy(l => l.AssignedAgentUserId!.Value)
            .Select(g => new { AgentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AgentId, x => x.Count, ct);

        return agents
            .Select(a => a.Id)
            .OrderBy(id => allCounts.TryGetValue(id, out var c) ? c : 0)
            .First();
    }

    public static bool IsOverdue(SalesLead lead, DateTime utcNow) =>
        lead.Stage == SalesLeadStage.New && lead.FirstContactedAtUtc == null && utcNow > lead.FirstContactDueUtc;

    public static SalesLeadItemDto ToDto(SalesLead l, Dictionary<Guid, string> agentNames, DateTime utcNow) =>
        new(
            l.Id,
            l.LeadCode,
            l.PropertyName,
            l.ContactName,
            l.ContactPhoneE164,
            l.ContactEmail,
            l.County,
            l.SubCounty,
            l.Area,
            l.Latitude,
            l.Longitude,
            l.EstimatedUnits,
            l.Source,
            l.Stage,
            l.LostReason,
            l.AssignedAgentUserId,
            l.AssignedAgentUserId.HasValue && agentNames.TryGetValue(l.AssignedAgentUserId.Value, out var name) ? name : null,
            l.FirstContactDueUtc,
            l.FirstContactedAtUtc,
            IsOverdue(l, utcNow),
            l.NextFollowUpUtc,
            l.Stage != SalesLeadStage.Live && l.Stage != SalesLeadStage.Lost && l.NextFollowUpUtc.HasValue && l.NextFollowUpUtc.Value <= utcNow.Date.AddDays(1),
            l.LoiDocumentName,
            l.AgreementDocumentName,
            l.IsCaretakerReferral,
            l.Notes,
            l.CreatedAt);
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetSalesDashboardHandler(IApplicationDbContext db)
    : IRequestHandler<GetSalesDashboardQuery, SalesDashboardDto>
{
    public async Task<SalesDashboardDto> Handle(GetSalesDashboardQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var targetSetting = await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "PilotMeterTargetUnits", ct);
        var pilotTarget = targetSetting != null && int.TryParse(targetSetting.Value, out var tVal) && tVal > 0 ? tVal : 400;

        var allLeads = await db.SalesLeads.AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(ct);

        var teamUsers = await db.ApplicationUsers.AsNoTracking()
            .Where(u => u.IsActive && (
                u.Role == UserRole.Admin ||
                u.Role == UserRole.SalesLead ||
                u.Role == UserRole.SalesAgent ||
                u.Role == UserRole.FieldAgent ||
                u.Role == UserRole.Support ||
                u.Role == UserRole.FinanceOfficer))
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        var agentNames = teamUsers.ToDictionary(u => u.Id, u => u.FullName);

        var territorySettings = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith("SalesArea:"))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var salesTeam = teamUsers.Select(u =>
        {
            territorySettings.TryGetValue($"SalesArea:{u.Id}", out var countiesCsv);
            return new SalesAgentSummaryDto(u.Id, u.FullName, u.Email, u.PhoneNumber, u.Role, countiesCsv ?? "");
        }).ToList();

        var filtered = allLeads.Where(l =>
            (!request.Stage.HasValue || l.Stage == request.Stage.Value) &&
            (!request.Source.HasValue || l.Source == request.Source.Value) &&
            (!request.AssignedAgentUserId.HasValue || l.AssignedAgentUserId == request.AssignedAgentUserId.Value) &&
            (string.IsNullOrWhiteSpace(request.Search) ||
             l.PropertyName.Contains(request.Search, StringComparison.OrdinalIgnoreCase) ||
             l.ContactName.Contains(request.Search, StringComparison.OrdinalIgnoreCase) ||
             l.LeadCode.Contains(request.Search, StringComparison.OrdinalIgnoreCase) ||
             (l.County?.Contains(request.Search, StringComparison.OrdinalIgnoreCase) ?? false)))
            .ToList();

        var activeLeads = allLeads.Where(l => l.Stage != SalesLeadStage.Lost).ToList();
        var loiOrHigher = allLeads.Where(l => l.Stage is SalesLeadStage.LoiSigned or SalesLeadStage.AgreementSigned or SalesLeadStage.Installed or SalesLeadStage.Live).ToList();
        var installedOrLive = allLeads.Where(l => l.Stage is SalesLeadStage.Installed or SalesLeadStage.Live).ToList();

        var committedUnits = loiOrHigher.Sum(l => l.EstimatedUnits);
        var liveUnits = installedOrLive.Sum(l => l.EstimatedUnits);
        var pipelineUnits = activeLeads.Sum(l => l.EstimatedUnits);
        var pilotPct = pilotTarget > 0 ? Math.Round(Math.Min(100.0, committedUnits * 100.0 / pilotTarget), 1) : 0.0;
        var leadToLoiPct = allLeads.Count > 0 ? Math.Round(loiOrHigher.Count * 100.0 / allLeads.Count, 1) : 0.0;
        var loiToLivePct = loiOrHigher.Count > 0 ? Math.Round(installedOrLive.Count * 100.0 / loiOrHigher.Count, 1) : 0.0;

        var leadDtos = filtered.Select(l => SalesAssignmentHelper.ToDto(l, agentNames, now)).ToList();
        var allDtos = allLeads.Select(l => SalesAssignmentHelper.ToDto(l, agentNames, now)).ToList();

        var byStage = Enum.GetValues<SalesLeadStage>()
            .Select(st => new PipelineStageStatDto(
                st,
                st.ToString(),
                allLeads.Count(l => l.Stage == st),
                allLeads.Where(l => l.Stage == st).Sum(l => l.EstimatedUnits)))
            .ToList();

        var bySource = Enum.GetValues<SalesLeadSource>()
            .Select(src => new LeadSourceStatDto(
                src,
                src.ToString(),
                allLeads.Count(l => l.Source == src),
                allLeads.Where(l => l.Source == src).Sum(l => l.EstimatedUnits)))
            .ToList();

        var byArea = allLeads
            .GroupBy(l => (l.County ?? l.Area ?? "Unspecified").Trim())
            .Select(g =>
            {
                var coords = g.Where(x => x.Latitude.HasValue && x.Longitude.HasValue).ToList();
                return new LeadAreaStatDto(
                    g.Key,
                    g.First().County,
                    g.Count(),
                    g.Sum(x => x.EstimatedUnits),
                    coords.Count > 0 ? coords.Average(x => x.Latitude!.Value) : null,
                    coords.Count > 0 ? coords.Average(x => x.Longitude!.Value) : null);
            })
            .OrderByDescending(a => a.TotalUnits)
            .ToList();

        var followUpsDue = allDtos
            .Where(l => l.IsOverdueSla || l.IsFollowUpDue)
            .OrderBy(l => l.IsOverdueSla ? 0 : 1)
            .ThenBy(l => l.NextFollowUpUtc ?? l.FirstContactDueUtc)
            .Take(25)
            .ToList();

        var referrals = await (
            from r in db.CaretakerReferrals.AsNoTracking()
            join p in db.Properties.AsNoTracking() on r.PropertyId equals p.Id
            join c in db.Persons.AsNoTracking() on r.CaretakerPersonId equals c.Id
            orderby r.CreatedAt descending
            select new CaretakerReferralItemDto(
                r.Id, p.Id, p.Name, c.FullName, r.LandlordName, r.LandlordPhoneE164,
                r.Status, r.RewardAmountKes, r.CreatedAt, r.AcceptedAtUtc)
        ).Take(30).ToListAsync(ct);

        var leaderboard = teamUsers
            .Where(u => u.Role is UserRole.SalesLead or UserRole.SalesAgent or UserRole.FieldAgent or UserRole.Admin)
            .Select(u =>
            {
                var mine = allLeads.Where(l => l.AssignedAgentUserId == u.Id).ToList();
                var myLoi = mine.Where(l => l.Stage is SalesLeadStage.LoiSigned or SalesLeadStage.AgreementSigned or SalesLeadStage.Installed or SalesLeadStage.Live).ToList();
                var myLive = mine.Where(l => l.Stage is SalesLeadStage.Installed or SalesLeadStage.Live).ToList();
                return new AgentLeaderboardItemDto(
                    u.Id,
                    u.FullName,
                    u.Role,
                    mine.Count,
                    myLoi.Count,
                    myLive.Count,
                    myLoi.Sum(l => l.EstimatedUnits),
                    myLive.Sum(l => l.EstimatedUnits),
                    mine.Count(l => SalesAssignmentHelper.IsOverdue(l, now)));
            })
            .OrderByDescending(x => x.LiveUnits)
            .ThenByDescending(x => x.CommittedUnits)
            .ThenByDescending(x => x.TotalAssignedLeads)
            .ToList();

        return new SalesDashboardDto(
            pilotTarget,
            allLeads.Count,
            pipelineUnits,
            committedUnits,
            liveUnits,
            pilotPct,
            leadToLoiPct,
            loiToLivePct,
            allDtos.Count(l => l.IsOverdueSla),
            followUpsDue.Count,
            byStage,
            bySource,
            byArea,
            followUpsDue,
            leadDtos,
            salesTeam,
            referrals,
            leaderboard);
    }
}

public class CreateSalesLeadHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateSalesLeadCommand, SalesLeadItemDto>
{
    public async Task<SalesLeadItemDto> Handle(CreateSalesLeadCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.PropertyName) || string.IsNullOrWhiteSpace(request.ContactName))
            throw new ValidationException("Property name and contact name are required.");

        var e164 = PhoneNormalizer.ToE164(request.ContactPhone);
        var now = DateTime.UtcNow;
        var assigneeId = request.AssignedAgentUserId ?? await SalesAssignmentHelper.ResolveAgentAsync(db, request.County, ct);

        var lead = SalesLead.Create(
            propertyName: request.PropertyName,
            contactName: request.ContactName,
            contactPhoneE164: e164,
            estimatedUnits: Math.Max(1, request.EstimatedUnits),
            source: request.Source,
            firstContactDueUtc: PermissionEngine.AddWorkingHours(now, 48),
            contactEmail: request.ContactEmail,
            county: request.County,
            subCounty: request.SubCounty,
            area: request.Area,
            latitude: request.Latitude,
            longitude: request.Longitude,
            assignedAgentUserId: assigneeId,
            isCaretakerReferral: request.IsCaretakerReferral || request.Source == SalesLeadSource.CaretakerReferral,
            notes: request.Notes,
            createdBy: currentUser.UserId ?? "Sales");

        db.SalesLeads.Add(lead);
        await db.SaveChangesAsync(ct);

        var names = assigneeId.HasValue
            ? await db.ApplicationUsers.AsNoTracking().Where(u => u.Id == assigneeId.Value).ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        return SalesAssignmentHelper.ToDto(lead, names, now);
    }
}

public class UpdateSalesLeadStageHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UpdateSalesLeadStageCommand, SalesLeadItemDto>
{
    public async Task<SalesLeadItemDto> Handle(UpdateSalesLeadStageCommand request, CancellationToken ct)
    {
        var lead = await db.SalesLeads.FirstOrDefaultAsync(l => l.Id == request.LeadId, ct)
            ?? throw new NotFoundException(nameof(SalesLead), request.LeadId);

        if (request.Stage == SalesLeadStage.Lost && string.IsNullOrWhiteSpace(request.LostReason))
            throw new ValidationException("A Lost reason is required when marking a lead as Lost.");

        var actor = currentUser.UserId ?? "Sales";
        if (request.AssignedAgentUserId.HasValue)
            lead.AssignAgent(request.AssignedAgentUserId.Value, actor);

        lead.MoveToStage(request.Stage, request.LostReason, request.NextFollowUpUtc, request.Notes, actor);

        if (lead.PropertyId.HasValue)
        {
            db.PropertyActivities.Add(PropertyActivity.Log(
                lead.PropertyId.Value,
                lead.AccountId,
                "SalesLeadStageUpdated",
                $"Sales lead {lead.LeadCode} moved to {request.Stage}",
                actor,
                request.Stage == SalesLeadStage.Lost ? $"Reason: {lead.LostReason}" : request.Notes));
        }

        await db.SaveChangesAsync(ct);

        var names = lead.AssignedAgentUserId.HasValue
            ? await db.ApplicationUsers.AsNoTracking().Where(u => u.Id == lead.AssignedAgentUserId.Value).ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        return SalesAssignmentHelper.ToDto(lead, names, DateTime.UtcNow);
    }
}

public class UploadSalesLeadDocumentHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<UploadSalesLeadDocumentCommand, SalesLeadItemDto>
{
    public async Task<SalesLeadItemDto> Handle(UploadSalesLeadDocumentCommand request, CancellationToken ct)
    {
        var lead = await db.SalesLeads.FirstOrDefaultAsync(l => l.Id == request.LeadId, ct)
            ?? throw new NotFoundException(nameof(SalesLead), request.LeadId);

        if (string.IsNullOrWhiteSpace(request.FileName) || string.IsNullOrWhiteSpace(request.DataUrl))
            throw new ValidationException("Document file name and payload are required.");

        var actor = currentUser.UserId ?? "Sales";
        if (request.DocumentKind.Equals("Agreement", StringComparison.OrdinalIgnoreCase))
            lead.AttachAgreement(request.FileName, request.DataUrl, actor);
        else
            lead.AttachLoi(request.FileName, request.DataUrl, actor);

        await db.SaveChangesAsync(ct);

        var names = lead.AssignedAgentUserId.HasValue
            ? await db.ApplicationUsers.AsNoTracking().Where(u => u.Id == lead.AssignedAgentUserId.Value).ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        return SalesAssignmentHelper.ToDto(lead, names, DateTime.UtcNow);
    }
}

public class GetSalesLeadDocumentHandler(IApplicationDbContext db)
    : IRequestHandler<GetSalesLeadDocumentQuery, SalesLeadDocumentDto>
{
    public async Task<SalesLeadDocumentDto> Handle(GetSalesLeadDocumentQuery request, CancellationToken ct)
    {
        var lead = await db.SalesLeads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == request.LeadId, ct)
            ?? throw new NotFoundException(nameof(SalesLead), request.LeadId);

        var isAgreement = request.DocumentKind.Equals("Agreement", StringComparison.OrdinalIgnoreCase);
        var name = isAgreement ? lead.AgreementDocumentName : lead.LoiDocumentName;
        var data = isAgreement ? lead.AgreementDocumentDataUrl : lead.LoiDocumentDataUrl;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(data))
            throw new NotFoundException("LeadDocument", $"{lead.LeadCode}:{request.DocumentKind}");

        return new SalesLeadDocumentDto(lead.Id, isAgreement ? "Agreement" : "LOI", name, data);
    }
}

public class SaveAgentTerritoryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<SaveAgentTerritoryCommand, Unit>
{
    public async Task<Unit> Handle(SaveAgentTerritoryCommand request, CancellationToken ct)
    {
        var key = $"SalesArea:{request.UserId}";
        var existing = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        var actor = currentUser.UserId ?? "Admin";

        if (existing == null)
        {
            db.SystemSettings.Add(SystemSetting.Create(key, request.CountiesCsv ?? "", SettingCategory.General, "SpaceKC Sales agent assigned county territories", false, actor));
        }
        else
        {
            existing.Update(request.CountiesCsv ?? "", actor);
        }

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class MarkCaretakerReferralPaidHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<MarkCaretakerReferralPaidCommand, Unit>
{
    public async Task<Unit> Handle(MarkCaretakerReferralPaidCommand request, CancellationToken ct)
    {
        var r = await db.CaretakerReferrals.FirstOrDefaultAsync(x => x.Id == request.ReferralId, ct)
            ?? throw new NotFoundException(nameof(CaretakerReferral), request.ReferralId);

        r.MarkRewardPaid(currentUser.UserId ?? "Finance");
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
