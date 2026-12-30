using System.Globalization;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Common.Security;
using MajiLedger.Application.Features.SetupChecklist;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MajiLedger.Application.Features.Imports;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public record BulkImportColumnSpecDto(
    string Key,
    string Label,
    bool Required,
    string Example);

public record BulkImportTemplateMetaDto(
    string ImportType,
    string Title,
    string Description,
    List<BulkImportColumnSpecDto> Columns,
    string SampleCsvContent);

public record BulkImportRowValidationDto(
    int RowIndex,
    string Status, // Ready | Warning | Error
    List<string> Messages,
    Dictionary<string, string?> NormalizedValues);

public record ValidateBulkImportResultDto(
    string ImportType,
    int TotalRows,
    int ReadyCount,
    int WarningCount,
    int ErrorCount,
    List<BulkImportRowValidationDto> Rows);

public record CommitBulkImportResultDto(
    string ImportType,
    int ImportedCount,
    int SkippedErrorCount,
    int WelcomeSmsSentCount,
    List<BulkImportRowValidationDto> FailedRows);

public record SendTenantSelfRegInviteResultDto(
    Guid RequestId,
    string InviteToken,
    string InviteUrl,
    bool SmsSent);

public record TenantSelfRegPublicDto(
    string InviteToken,
    Guid PropertyId,
    string PropertyName,
    string? Location,
    string MaskedTargetPhone,
    Guid? SuggestedApartmentId,
    TenantSelfRegistrationStatus Status,
    List<AvailableUnitChoiceDto> Units);

public record AvailableUnitChoiceDto(
    Guid Id,
    string UnitNumber,
    decimal MonthlyRent,
    bool IsOccupied);

// ── Commands & Queries ────────────────────────────────────────────────────────

public record GetImportTemplateQuery(string ImportType) : IRequest<BulkImportTemplateMetaDto>;

public record ValidateBulkImportCommand(
    Guid PropertyId,
    string ImportType,
    List<Dictionary<string, string?>> Rows,
    Dictionary<string, string>? ColumnMapping = null) : IRequest<ValidateBulkImportResultDto>;

public record CommitBulkImportCommand(
    Guid PropertyId,
    string ImportType,
    List<Dictionary<string, string?>> Rows,
    Dictionary<string, string>? ColumnMapping = null,
    bool SendWelcomeSms = false,
    string? SiteOriginUrl = null) : IRequest<CommitBulkImportResultDto>;

public record AddSingleTenantToUnitCommand(
    Guid PropertyId,
    Guid UnitId,
    string FullName,
    string PhoneNumber,
    string? Email = null,
    string? NationalId = null,
    decimal? MonthlyRent = null,
    decimal? SecurityDeposit = null,
    DateTime? StartDate = null,
    bool SendWelcomeSms = true,
    string? SiteOriginUrl = null) : IRequest<Guid>;

public record SendTenantSelfRegInviteCommand(
    Guid PropertyId,
    string PhoneNumber,
    Guid? ApartmentId = null,
    string? SiteOriginUrl = null) : IRequest<SendTenantSelfRegInviteResultDto>;

public record GetTenantSelfRegDetailsQuery(string Token) : IRequest<TenantSelfRegPublicDto>;

public record SubmitTenantSelfRegCommand(
    string Token,
    string FullName,
    string PhoneNumber,
    Guid? ApartmentId,
    string? Email,
    string? NationalId,
    DateTime? MoveInDate,
    string? Notes) : IRequest<Unit>;

public record ApproveTenantSelfRegCommand(
    Guid RequestId,
    Guid? OverrideApartmentId = null,
    decimal? MonthlyRent = null,
    decimal? SecurityDeposit = null,
    bool SendWelcomeSms = true,
    string? SiteOriginUrl = null) : IRequest<Guid>;

public record RejectTenantSelfRegCommand(Guid RequestId, string Reason) : IRequest<Unit>;

// ── Helper Logic ──────────────────────────────────────────────────────────────

internal static class ImportHelpers
{
    public static List<BulkImportColumnSpecDto> GetColumns(string importType) =>
        NormalizeType(importType) switch
        {
            "Units" =>
            [
                new("unit", "Unit Label", true, "A101"),
                new("type", "Unit Type / Category", false, "1 Bedroom"),
                new("rent", "Monthly Rent (KES)", true, "15000"),
                new("deposit", "Security Deposit (KES)", false, "15000"),
                new("floor", "Floor", false, "1st"),
                new("building", "Block / Building", false, "Main Block")
            ],
            "OpeningArrears" =>
            [
                new("unit", "Unit Label", true, "A101"),
                new("phone", "Tenant Phone (Optional)", false, "+254712345678"),
                new("arrears", "Opening Arrears (KES)", true, "7500"),
                new("notes", "Arrears Notes", false, "Balance brought forward from Dec")
            ],
            _ =>
            [
                new("fullName", "Tenant Full Name", true, "Jane Wanjiku"),
                new("phone", "Phone Number", true, "+254712345678"),
                new("unit", "Unit Label", false, "A101"),
                new("email", "Email", false, "jane@example.com"),
                new("nationalId", "ID / Passport Number", false, "12345678"),
                new("rent", "Monthly Rent Override (KES)", false, "15000"),
                new("deposit", "Deposit (KES)", false, "15000"),
                new("startDate", "Move-in Date (YYYY-MM-DD)", false, "2026-12-01")
            ]
        };

    public static string NormalizeType(string type)
    {
        var t = (type ?? string.Empty).Trim().Replace("-", "").Replace("_", "").Replace(" ", "");
        if (t.Equals("Units", StringComparison.OrdinalIgnoreCase)) return "Units";
        if (t.Equals("OpeningArrears", StringComparison.OrdinalIgnoreCase) || t.Equals("Arrears", StringComparison.OrdinalIgnoreCase))
            return "OpeningArrears";
        return "Tenants";
    }

    public static string? ReadField(
        Dictionary<string, string?> row,
        string canonicalKey,
        Dictionary<string, string>? columnMapping)
    {
        if (columnMapping != null && columnMapping.TryGetValue(canonicalKey, out var mappedHeader) &&
            !string.IsNullOrWhiteSpace(mappedHeader) &&
            row.TryGetValue(mappedHeader, out var mappedVal))
        {
            return mappedVal?.Trim();
        }

        // Direct or case-insensitive / alias match
        var aliases = canonicalKey switch
        {
            "unit" => new[] { "unit", "unitnumber", "unit_number", "unit label", "house", "house_number", "room" },
            "type" => new[] { "type", "unittype", "category", "unit_type", "house_type" },
            "rent" => new[] { "rent", "monthlyrent", "monthly_rent", "rent_kes" },
            "deposit" => new[] { "deposit", "securitydeposit", "security_deposit", "deposit_kes" },
            "floor" => new[] { "floor", "level" },
            "building" => new[] { "building", "block" },
            "fullName" => new[] { "fullname", "full_name", "name", "tenantname", "tenant_name" },
            "phone" => new[] { "phone", "phonenumber", "phone_number", "mobile", "whatsapp", "tenantphone" },
            "email" => new[] { "email", "emailaddress" },
            "nationalId" => new[] { "nationalid", "national_id", "id", "idnumber", "id_number" },
            "startDate" => new[] { "startdate", "start_date", "moveindate", "move_in_date" },
            "arrears" => new[] { "arrears", "openingarrears", "opening_arrears", "balance", "amount" },
            "notes" => new[] { "notes", "description", "reason" },
            _ => [canonicalKey]
        };

        foreach (var kvp in row)
        {
            var normHeader = kvp.Key.Trim().Replace(" ", "").ToLowerInvariant();
            if (aliases.Any(a => a.Replace(" ", "").ToLowerInvariant() == normHeader))
                return kvp.Value?.Trim();
        }

        return null;
    }

    public static async Task<(Person Person, Tenant Tenant, ApplicationUser User)> EnsureTenantIdentityAsync(
        IApplicationDbContext db,
        string fullName,
        string phoneInput,
        string? email,
        string? nationalId,
        string createdBy,
        CancellationToken ct)
    {
        var e164 = PhoneNormalizer.ToE164(phoneInput);
        var digits = PhoneNormalizer.NormalizeDigits(phoneInput);

        var person = await db.Persons.FirstOrDefaultAsync(p => p.PhoneNumber == e164 || p.PhoneNumber == digits, ct);
        if (person == null)
        {
            person = Person.Create(e164, fullName.Trim(), email, nationalId, phoneConfirmed: false, createdBy: createdBy);
            db.Persons.Add(person);
            await db.SaveChangesAsync(ct);
        }

        var names = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = names.Length > 0 ? names[0] : fullName.Trim();
        var last = names.Length > 1 ? string.Join(" ", names.Skip(1)) : "-";

        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.PhoneNumber == e164 || t.PhoneNumber == digits, ct);
        if (tenant == null)
        {
            tenant = Tenant.Create(first, last, e164, email: email, nationalId: nationalId, createdBy: createdBy);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(ct);
        }

        var user = await db.ApplicationUsers.FirstOrDefaultAsync(u => u.PhoneNumber == e164 || u.PhoneNumber == digits || u.PersonId == person.Id, ct);
        if (user == null)
        {
            var safeEmail = !string.IsNullOrWhiteSpace(email) && !await db.ApplicationUsers.AnyAsync(u => u.Email == email.Trim().ToLowerInvariant(), ct)
                ? email.Trim().ToLowerInvariant()
                : $"{digits}@tenant.majiledger.local";
            user = ApplicationUser.Create(safeEmail, e164, fullName.Trim(), Convert.ToHexString(Guid.NewGuid().ToByteArray()), UserRole.Tenant, tenantId: tenant.Id, personId: person.Id);
            db.ApplicationUsers.Add(user);
            await db.SaveChangesAsync(ct);
        }
        else if (!user.PersonId.HasValue || !user.TenantId.HasValue)
        {
            if (!user.PersonId.HasValue) user.LinkPerson(person.Id);
            if (!user.TenantId.HasValue) user.LinkToTenant(tenant.Id);
        }

        if (!tenant.UserId.HasValue)
            tenant.LinkUser(user.Id, createdBy);

        return (person, tenant, user);
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

public class GetImportTemplateHandler : IRequestHandler<GetImportTemplateQuery, BulkImportTemplateMetaDto>
{
    public Task<BulkImportTemplateMetaDto> Handle(GetImportTemplateQuery request, CancellationToken ct)
    {
        var type = ImportHelpers.NormalizeType(request.ImportType);
        var cols = ImportHelpers.GetColumns(type);
        var headerLine = string.Join(",", cols.Select(c => c.Key));
        var sampleLine = string.Join(",", cols.Select(c => $"\"{c.Example}\""));
        var csv = $"{headerLine}\n{sampleLine}\n";

        var (title, desc) = type switch
        {
            "Units" => ("Import Units", "Upload unit labels, unit type, monthly rent, and deposit (respects 100-unit free account limit)."),
            "OpeningArrears" => ("Import Opening Arrears", "Bring forward existing unpaid rent/utility balances by unit number."),
            _ => ("Import Tenants", "Bulk upload tenants and optionally link them directly to vacant units.")
        };

        return Task.FromResult(new BulkImportTemplateMetaDto(type, title, desc, cols, csv));
    }
}

public class ValidateBulkImportHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<ValidateBulkImportCommand, ValidateBulkImportResultDto>
{
    public async Task<ValidateBulkImportResultDto> Handle(ValidateBulkImportCommand request, CancellationToken ct)
    {
        var type = ImportHelpers.NormalizeType(request.ImportType);
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct);

        var existingUnits = await db.Apartments
            .AsNoTracking()
            .Where(a => a.PropertyId == prop.Id && !a.IsDeleted && !a.IsArchived)
            .Select(a => new { a.Id, a.UnitNumber, a.IsOccupied, a.MonthlyRent })
            .ToListAsync(ct);

        var unitByLabel = existingUnits.ToDictionary(u => u.UnitNumber.Trim().ToLowerInvariant(), u => u);
        var accountActiveUnits = account != null
            ? await db.Apartments.AsNoTracking().CountAsync(a => !a.IsArchived && a.Property != null && a.Property.AccountId == account.Id, ct)
            : existingUnits.Count;

        var rowsOut = new List<BulkImportRowValidationDto>();
        var seenBatchKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newUnitsProjected = 0;

        for (var i = 0; i < request.Rows.Count; i++)
        {
            var rawRow = request.Rows[i];
            var messages = new List<string>();
            var hasError = false;
            var hasWarning = false;
            var norm = new Dictionary<string, string?>();

            if (type == "Units")
            {
                var unit = ImportHelpers.ReadField(rawRow, "unit", request.ColumnMapping);
                var unitType = ImportHelpers.ReadField(rawRow, "type", request.ColumnMapping);
                var rentStr = ImportHelpers.ReadField(rawRow, "rent", request.ColumnMapping);
                var depStr = ImportHelpers.ReadField(rawRow, "deposit", request.ColumnMapping);
                var floor = ImportHelpers.ReadField(rawRow, "floor", request.ColumnMapping);
                var building = ImportHelpers.ReadField(rawRow, "building", request.ColumnMapping);

                if (string.IsNullOrWhiteSpace(unit)) { hasError = true; messages.Add("Unit label is required."); }
                else if (!seenBatchKeys.Add(unit)) { hasError = true; messages.Add($"Duplicate unit '{unit}' in file."); }

                if (!decimal.TryParse(rentStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var rent) || rent < 0)
                {
                    hasError = true;
                    messages.Add("Rent must be a valid non-negative number.");
                }
                var dep = 0m;
                if (!string.IsNullOrWhiteSpace(depStr) && (!decimal.TryParse(depStr, NumberStyles.Number, CultureInfo.InvariantCulture, out dep) || dep < 0))
                {
                    hasError = true;
                    messages.Add("Deposit must be a non-negative number.");
                }

                if (!string.IsNullOrWhiteSpace(unit))
                {
                    if (unitByLabel.ContainsKey(unit.Trim().ToLowerInvariant()))
                    {
                        hasWarning = true;
                        messages.Add($"Unit '{unit}' already exists and will be updated.");
                    }
                    else
                    {
                        newUnitsProjected++;
                        if (account != null && account.PlanType == AccountPlanType.Free && accountActiveUnits + newUnitsProjected > account.UnitLimit)
                        {
                            hasError = true;
                            messages.Add($"Exceeds 100-unit free account limit.");
                        }
                    }
                }

                norm["unit"] = unit;
                norm["type"] = unitType;
                norm["rent"] = rentStr;
                norm["deposit"] = string.IsNullOrWhiteSpace(depStr) ? "0" : depStr;
                norm["floor"] = floor;
                norm["building"] = string.IsNullOrWhiteSpace(building) ? "Main Block" : building;
            }
            else if (type == "OpeningArrears")
            {
                var unit = ImportHelpers.ReadField(rawRow, "unit", request.ColumnMapping);
                var phone = ImportHelpers.ReadField(rawRow, "phone", request.ColumnMapping);
                var arrearsStr = ImportHelpers.ReadField(rawRow, "arrears", request.ColumnMapping);
                var notes = ImportHelpers.ReadField(rawRow, "notes", request.ColumnMapping);

                if (string.IsNullOrWhiteSpace(unit) || !unitByLabel.ContainsKey(unit.Trim().ToLowerInvariant()))
                {
                    hasError = true;
                    messages.Add($"Unit '{unit ?? ""}' not found in {prop.Name}.");
                }
                if (!decimal.TryParse(arrearsStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var arr) || arr <= 0)
                {
                    hasError = true;
                    messages.Add("Opening arrears must be greater than 0.");
                }
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    try { norm["phone"] = PhoneNormalizer.ToE164(phone); }
                    catch { hasWarning = true; messages.Add("Phone number looks invalid; arrears will match by Unit."); norm["phone"] = phone; }
                }

                norm["unit"] = unit;
                norm["arrears"] = arrearsStr;
                norm["notes"] = notes;
            }
            else // Tenants
            {
                var fullName = ImportHelpers.ReadField(rawRow, "fullName", request.ColumnMapping);
                var phone = ImportHelpers.ReadField(rawRow, "phone", request.ColumnMapping);
                var unit = ImportHelpers.ReadField(rawRow, "unit", request.ColumnMapping);
                var email = ImportHelpers.ReadField(rawRow, "email", request.ColumnMapping);
                var nationalId = ImportHelpers.ReadField(rawRow, "nationalId", request.ColumnMapping);
                var rentStr = ImportHelpers.ReadField(rawRow, "rent", request.ColumnMapping);
                var depStr = ImportHelpers.ReadField(rawRow, "deposit", request.ColumnMapping);
                var startStr = ImportHelpers.ReadField(rawRow, "startDate", request.ColumnMapping);

                if (string.IsNullOrWhiteSpace(fullName)) { hasError = true; messages.Add("Full name is required."); }
                if (string.IsNullOrWhiteSpace(phone)) { hasError = true; messages.Add("Phone number is required."); }
                else
                {
                    try
                    {
                        var e164 = PhoneNormalizer.ToE164(phone);
                        norm["phone"] = e164;
                        if (!seenBatchKeys.Add(e164))
                        {
                            hasWarning = true;
                            messages.Add($"Phone '{e164}' appears multiple times in file.");
                        }
                    }
                    catch
                    {
                        hasError = true;
                        messages.Add($"Invalid phone '{phone}'. Expected e.g. +254712345678.");
                        norm["phone"] = phone;
                    }
                }

                if (!string.IsNullOrWhiteSpace(unit))
                {
                    if (!unitByLabel.TryGetValue(unit.Trim().ToLowerInvariant(), out var match))
                    {
                        hasError = true;
                        messages.Add($"Unit '{unit}' not found in {prop.Name}.");
                    }
                    else if (match.IsOccupied)
                    {
                        hasWarning = true;
                        messages.Add($"Unit '{unit}' is already occupied — tenant profile will be saved without reassigning lease.");
                    }
                }
                else
                {
                    hasWarning = true;
                    messages.Add("No unit specified — tenant will be added unassigned.");
                }

                norm["fullName"] = fullName;
                norm["unit"] = unit;
                norm["email"] = email;
                norm["nationalId"] = nationalId;
                norm["rent"] = rentStr;
                norm["deposit"] = depStr;
                norm["startDate"] = startStr;
            }

            var status = hasError ? "Error" : (hasWarning ? "Warning" : "Ready");
            rowsOut.Add(new BulkImportRowValidationDto(i + 1, status, messages, norm));
        }

        return new ValidateBulkImportResultDto(
            type,
            rowsOut.Count,
            rowsOut.Count(r => r.Status == "Ready"),
            rowsOut.Count(r => r.Status == "Warning"),
            rowsOut.Count(r => r.Status == "Error"),
            rowsOut);
    }
}

public class CommitBulkImportHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null,
    ILogger<CommitBulkImportHandler>? logger = null)
    : IRequestHandler<CommitBulkImportCommand, CommitBulkImportResultDto>
{
    public async Task<CommitBulkImportResultDto> Handle(CommitBulkImportCommand request, CancellationToken ct)
    {
        var validation = await new ValidateBulkImportHandler(db, currentUser)
            .Handle(new ValidateBulkImportCommand(request.PropertyId, request.ImportType, request.Rows, request.ColumnMapping), ct);

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var actor = currentUser.UserId ?? "Importer";
        var imported = 0;
        var smsSent = 0;

        var defaultBuilding = prop.Buildings.OrderBy(b => b.CreatedAt).FirstOrDefault();
        if (defaultBuilding == null)
        {
            defaultBuilding = Building.Create(prop.Id, "Main Block", createdBy: actor);
            db.Buildings.Add(defaultBuilding);
            await db.SaveChangesAsync(ct);
        }

        foreach (var row in validation.Rows.Where(r => r.Status != "Error"))
        {
            var v = row.NormalizedValues;
            if (validation.ImportType == "Units")
            {
                var label = v.GetValueOrDefault("unit")!.Trim();
                var rent = decimal.TryParse(v.GetValueOrDefault("rent"), NumberStyles.Number, CultureInfo.InvariantCulture, out var r) ? r : 0m;
                var dep = decimal.TryParse(v.GetValueOrDefault("deposit"), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
                var cat = v.GetValueOrDefault("type");
                var floor = v.GetValueOrDefault("floor");

                var existingApt = await db.Apartments
                    .FirstOrDefaultAsync(a => a.PropertyId == prop.Id && !a.IsArchived && a.UnitNumber.ToLower() == label.ToLower(), ct);

                if (existingApt != null)
                {
                    existingApt.Update(label, floor, existingApt.Description, existingApt.UnitTypeId, rent, actor);
                    existingApt.SetDepositAndArrears(dep, existingApt.OpeningArrears, cat, actor);
                }
                else
                {
                    db.Apartments.Add(Apartment.Create(defaultBuilding.Id, label, floor, null, actor, prop.Id, null, rent, dep, 0m, cat));
                }
                prop.MarkChecklistProgress(unitsAdded: true, updatedBy: actor);
                imported++;
            }
            else if (validation.ImportType == "OpeningArrears")
            {
                var label = v.GetValueOrDefault("unit")!.Trim();
                var amount = decimal.Parse(v.GetValueOrDefault("arrears")!, NumberStyles.Number, CultureInfo.InvariantCulture);
                var notes = v.GetValueOrDefault("notes") ?? "Opening arrears imported";

                var apt = await db.Apartments
                    .Include(a => a.Tenancies.Where(t => t.Status == TenancyStatus.Active))
                    .FirstAsync(a => a.PropertyId == prop.Id && !a.IsArchived && a.UnitNumber.ToLower() == label.ToLower(), ct);

                apt.SetDepositAndArrears(apt.DepositAmount, amount, apt.UnitCategory, actor);
                var activeTenancy = apt.Tenancies.FirstOrDefault(t => t.Status == TenancyStatus.Active);
                if (activeTenancy != null)
                {
                    var period = DateTime.UtcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                    db.RentCharges.Add(RentCharge.Create(
                        $"ARR-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..18],
                        activeTenancy.Id,
                        activeTenancy.TenantId,
                        prop.Id,
                        apt.Id,
                        period,
                        DateTime.UtcNow.Date,
                        DateTime.UtcNow.Date.AddDays(5),
                        amount,
                        notes,
                        actor));
                }
                imported++;
            }
            else // Tenants
            {
                var fullName = v.GetValueOrDefault("fullName")!;
                var phone = v.GetValueOrDefault("phone")!;
                var email = v.GetValueOrDefault("email");
                var nationalId = v.GetValueOrDefault("nationalId");
                var unitLabel = v.GetValueOrDefault("unit");

                var (_, tenant, _) = await ImportHelpers.EnsureTenantIdentityAsync(db, fullName, phone, email, nationalId, actor, ct);

                if (!string.IsNullOrWhiteSpace(unitLabel))
                {
                    var apt = await db.Apartments
                        .FirstOrDefaultAsync(a => a.PropertyId == prop.Id && !a.IsArchived && a.UnitNumber.ToLower() == unitLabel.Trim().ToLower(), ct);

                    if (apt != null && !apt.IsOccupied && !await db.Tenancies.AnyAsync(t => t.ApartmentId == apt.Id && t.Status == TenancyStatus.Active, ct))
                    {
                        var rent = decimal.TryParse(v.GetValueOrDefault("rent"), NumberStyles.Number, CultureInfo.InvariantCulture, out var rVal) && rVal > 0
                            ? rVal
                            : apt.MonthlyRent;
                        var dep = decimal.TryParse(v.GetValueOrDefault("deposit"), NumberStyles.Number, CultureInfo.InvariantCulture, out var dVal) && dVal >= 0
                            ? dVal
                            : apt.DepositAmount;
                        var startDate = DateTime.TryParse(v.GetValueOrDefault("startDate"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var sd)
                            ? sd.Date
                            : DateTime.UtcNow.Date;

                        var tenancy = Tenancy.Create(
                            apt.Id,
                            tenant.Id,
                            rent,
                            dep,
                            startDate,
                            $"TEN-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
                            createdBy: actor);
                        db.Tenancies.Add(tenancy);
                        apt.MarkOccupied(actor);
                        await Mooveinn.MooveinnLifecycleHelper.AutoCloseForUnitAsync(db, apt.Id, actor, ct);
                    }
                }

                prop.MarkChecklistProgress(tenantsAdded: true, updatedBy: actor);
                imported++;

                if (request.SendWelcomeSms && smsGateway != null)
                {
                    try
                    {
                        var loginUrl = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/login";
                        var msg = $"Welcome to {prop.Name} on MajiLedger! Sign in with your phone ({tenant.PhoneNumber}) via SMS code at {loginUrl}.";
                        await smsGateway.SendSmsAsync(PhoneNormalizer.NormalizeDigits(tenant.PhoneNumber), msg, ct);
                        smsSent++;
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning(ex, "Welcome SMS failed during import for {Phone}", tenant.PhoneNumber);
                    }
                }
            }
        }

        db.PropertyActivities.Add(PropertyActivity.Log(
            prop.Id,
            prop.AccountId,
            "BulkImportCommitted",
            $"Imported {imported} {validation.ImportType} rows ({validation.ErrorCount} failed skipped)",
            actor));

        await db.SaveChangesAsync(ct);

        return new CommitBulkImportResultDto(
            validation.ImportType,
            imported,
            validation.ErrorCount,
            smsSent,
            validation.Rows.Where(r => r.Status == "Error").ToList());
    }
}

public class AddSingleTenantToUnitHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<AddSingleTenantToUnitCommand, Guid>
{
    public async Task<Guid> Handle(AddSingleTenantToUnitCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ValidationException("Tenant name is required.");

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var apt = await db.Apartments
            .FirstOrDefaultAsync(a => a.Id == request.UnitId && a.PropertyId == prop.Id && !a.IsArchived, ct)
            ?? throw new NotFoundException(nameof(Apartment), request.UnitId);

        if (apt.IsOccupied || await db.Tenancies.AnyAsync(t => t.ApartmentId == apt.Id && t.Status == TenancyStatus.Active, ct))
            throw new ConflictException($"Unit '{apt.UnitNumber}' already has an active tenant.");

        var actor = currentUser.UserId ?? "Manager";
        var (_, tenant, _) = await ImportHelpers.EnsureTenantIdentityAsync(db, request.FullName, request.PhoneNumber, request.Email, request.NationalId, actor, ct);

        var tenancy = Tenancy.Create(
            apt.Id,
            tenant.Id,
            request.MonthlyRent ?? apt.MonthlyRent,
            request.SecurityDeposit ?? apt.DepositAmount,
            (request.StartDate ?? DateTime.UtcNow).Date,
            $"TEN-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
            createdBy: actor);

        db.Tenancies.Add(tenancy);
        apt.MarkOccupied(actor);
        await Mooveinn.MooveinnLifecycleHelper.AutoCloseForUnitAsync(db, apt.Id, actor, ct);
        prop.MarkChecklistProgress(tenantsAdded: true, updatedBy: actor);
        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, prop.AccountId, "TenantAdded", $"Added {tenant.FullName} to unit {apt.UnitNumber}", actor));

        await db.SaveChangesAsync(ct);

        if (request.SendWelcomeSms && smsGateway != null)
        {
            var loginUrl = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/login";
            await smsGateway.SendSmsAsync(
                PhoneNormalizer.NormalizeDigits(tenant.PhoneNumber),
                $"MajiLedger: You've been checked into {prop.Name}, {apt.UnitNumber}. Sign in with your phone via SMS at {loginUrl}.",
                ct);
        }

        return tenant.Id;
    }
}

public class SendTenantSelfRegInviteHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<SendTenantSelfRegInviteCommand, SendTenantSelfRegInviteResultDto>
{
    public async Task<SendTenantSelfRegInviteResultDto> Handle(SendTenantSelfRegInviteCommand request, CancellationToken ct)
    {
        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, request.PropertyId, ct);
        var account = await SetupAccessHelper.EnsureAccountForPropertyAsync(db, prop, currentUser, ct)
            ?? throw new ValidationException("Workspace account not found.");

        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        var digits = PhoneNormalizer.NormalizeDigits(request.PhoneNumber);
        var actor = currentUser.UserId ?? "Manager";

        var req = TenantSelfRegistrationRequest.IssueInvite(prop.Id, account.Id, e164, request.ApartmentId, actor);
        db.TenantSelfRegistrationRequests.Add(req);
        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, account.Id, "TenantSelfRegSent", $"Sent tenant self-registration SMS link to {e164}", actor));
        await db.SaveChangesAsync(ct);

        var url = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/tenant-self-register?token={req.InviteToken}";
        var smsSent = false;
        if (smsGateway != null)
        {
            await smsGateway.SendSmsAsync(digits, $"MajiLedger: Register your tenancy at {prop.Name} in 1 minute: {url}", ct);
            smsSent = true;
        }

        return new SendTenantSelfRegInviteResultDto(req.Id, req.InviteToken, url, smsSent);
    }
}

public class GetTenantSelfRegDetailsHandler(IApplicationDbContext db)
    : IRequestHandler<GetTenantSelfRegDetailsQuery, TenantSelfRegPublicDto>
{
    public async Task<TenantSelfRegPublicDto> Handle(GetTenantSelfRegDetailsQuery request, CancellationToken ct)
    {
        var token = (request.Token ?? string.Empty).Trim().ToUpperInvariant();
        var req = await db.TenantSelfRegistrationRequests
            .AsNoTracking()
            .Include(r => r.Property)
            .FirstOrDefaultAsync(r => r.InviteToken == token, ct)
            ?? throw new NotFoundException(nameof(TenantSelfRegistrationRequest), token);

        var units = await db.Apartments
            .AsNoTracking()
            .Where(a => a.PropertyId == req.PropertyId && !a.IsArchived && !a.IsDeleted)
            .OrderBy(a => a.UnitNumber)
            .Select(a => new AvailableUnitChoiceDto(a.Id, a.UnitNumber, a.MonthlyRent, a.IsOccupied))
            .ToListAsync(ct);

        return new TenantSelfRegPublicDto(
            req.InviteToken,
            req.PropertyId,
            req.Property.Name,
            req.Property.PhysicalAddress ?? req.Property.Town ?? req.Property.County,
            PhoneNormalizer.Mask(req.TargetPhoneE164),
            req.SuggestedApartmentId,
            req.Status,
            units);
    }
}

public class SubmitTenantSelfRegHandler(IApplicationDbContext db)
    : IRequestHandler<SubmitTenantSelfRegCommand, Unit>
{
    public async Task<Unit> Handle(SubmitTenantSelfRegCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ValidationException("Full name is required.");

        var token = (request.Token ?? string.Empty).Trim().ToUpperInvariant();
        var req = await db.TenantSelfRegistrationRequests
            .FirstOrDefaultAsync(r => r.InviteToken == token, ct)
            ?? throw new NotFoundException(nameof(TenantSelfRegistrationRequest), token);

        if (req.Status == TenantSelfRegistrationStatus.Approved)
            throw new ValidationException("This self-registration link has already been approved.");

        var e164 = PhoneNormalizer.ToE164(request.PhoneNumber);
        req.SubmitDetails(request.FullName, e164, request.ApartmentId, request.Email, request.NationalId, request.MoveInDate, request.Notes);

        db.PropertyActivities.Add(PropertyActivity.Log(
            req.PropertyId,
            req.AccountId,
            "TenantSelfRegSubmitted",
            $"{request.FullName.Trim()} ({e164}) submitted tenant details for approval",
            request.FullName.Trim()));

        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public class ApproveTenantSelfRegHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    ISmsGatewayService? smsGateway = null)
    : IRequestHandler<ApproveTenantSelfRegCommand, Guid>
{
    public async Task<Guid> Handle(ApproveTenantSelfRegCommand request, CancellationToken ct)
    {
        var req = await db.TenantSelfRegistrationRequests
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, ct)
            ?? throw new NotFoundException(nameof(TenantSelfRegistrationRequest), request.RequestId);

        var prop = await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, req.PropertyId, ct);
        if (req.Status != TenantSelfRegistrationStatus.PendingApproval && req.Status != TenantSelfRegistrationStatus.LinkIssued)
            throw new ValidationException("Self-registration request is already processed.");
        if (string.IsNullOrWhiteSpace(req.SubmittedFullName))
            throw new ValidationException("Tenant has not submitted their details yet.");

        var actor = currentUser.UserId ?? "Manager";
        var (_, tenant, _) = await ImportHelpers.EnsureTenantIdentityAsync(db, req.SubmittedFullName, req.TargetPhoneE164, req.SubmittedEmail, req.SubmittedNationalId, actor, ct);

        Guid? tenancyId = null;
        var unitId = request.OverrideApartmentId ?? req.SuggestedApartmentId;
        if (unitId.HasValue)
        {
            var apt = await db.Apartments.FirstOrDefaultAsync(a => a.Id == unitId.Value && a.PropertyId == prop.Id && !a.IsArchived, ct);
            if (apt != null && !apt.IsOccupied && !await db.Tenancies.AnyAsync(t => t.ApartmentId == apt.Id && t.Status == TenancyStatus.Active, ct))
            {
                var tenancy = Tenancy.Create(
                    apt.Id,
                    tenant.Id,
                    request.MonthlyRent ?? apt.MonthlyRent,
                    request.SecurityDeposit ?? apt.DepositAmount,
                    req.MoveInDate ?? DateTime.UtcNow.Date,
                    $"TEN-{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
                    createdBy: actor);
                db.Tenancies.Add(tenancy);
                apt.MarkOccupied(actor);
                await Mooveinn.MooveinnLifecycleHelper.AutoCloseForUnitAsync(db, apt.Id, actor, ct);
                tenancyId = tenancy.Id;
            }
        }

        req.Approve(tenant.Id, tenancyId, actor);
        prop.MarkChecklistProgress(tenantsAdded: true, updatedBy: actor);
        db.PropertyActivities.Add(PropertyActivity.Log(prop.Id, prop.AccountId, "TenantSelfRegApproved", $"Approved self-registered tenant {tenant.FullName}", actor));
        await db.SaveChangesAsync(ct);

        if (request.SendWelcomeSms && smsGateway != null)
        {
            var loginUrl = $"{(request.SiteOriginUrl ?? "https://majiledger.spacekc.com").TrimEnd('/')}/login";
            await smsGateway.SendSmsAsync(
                PhoneNormalizer.NormalizeDigits(tenant.PhoneNumber),
                $"MajiLedger: Your tenant profile at {prop.Name} is approved! Sign in at {loginUrl} with {tenant.PhoneNumber}.",
                ct);
        }

        return tenant.Id;
    }
}

public class RejectTenantSelfRegHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<RejectTenantSelfRegCommand, Unit>
{
    public async Task<Unit> Handle(RejectTenantSelfRegCommand request, CancellationToken ct)
    {
        var req = await db.TenantSelfRegistrationRequests
            .FirstOrDefaultAsync(r => r.Id == request.RequestId, ct)
            ?? throw new NotFoundException(nameof(TenantSelfRegistrationRequest), request.RequestId);

        await SetupAccessHelper.LoadAuthorizedPropertyAsync(db, currentUser, req.PropertyId, ct);
        req.Reject(request.Reason, currentUser.UserId ?? "Manager");
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
