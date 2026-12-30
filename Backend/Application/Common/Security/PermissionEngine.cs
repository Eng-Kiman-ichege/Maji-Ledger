using System.Text.Json;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Application.Common.Security;

/// <summary>
/// Central Phase 1 permission matrix covering the 7 MajiLedger rights areas and 4 access levels,
/// plus ready-made role templates for Landlords, Property Managers, Agencies, Caretakers, Accountants, and Developers.
/// </summary>
public static class PermissionEngine
{
    public static readonly IReadOnlyList<RightsAreaDefinition> Areas =
    [
        new("PropertiesUnits", "Properties & Units", "View or edit buildings, unit ranges, rent/deposit pricing, and unit archiving."),
        new("TenantsLeases", "Tenants & Leases", "Add, import, approve self-registered tenants, and manage tenancies."),
        new("RentInvoices", "Rent & Invoices", "Generate monthly invoices, opening arrears, adjustments, and move-out notices."),
        new("WaterMetersReadings", "Water, Meters & Readings", "Record manual meter scans/photos, download registers, and manage water tariffs."),
        new("PaymentsStatements", "Payments & Statements", "View M-Pesa matching, owner statements, commissions, and payouts."),
        new("TeamPermissions", "Team & Permissions", "Invite team members by SMS, create custom roles, and process the approval queue."),
        new("MessagingSmsWallet", "Messaging & SMS Wallet", "Top up SMS wallet via M-Pesa, preview costs, and send rent/water SMS bills.")
    ];

    public static readonly IReadOnlyList<RoleTemplateDefinition> Templates =
    [
        new("Landlord", "Landlord / Owner", PropertyRoleType.Landlord, "Full ownership control including approvals across all 7 areas.", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.Approve,
            ["TenantsLeases"] = PermissionAccessLevel.Approve,
            ["RentInvoices"] = PermissionAccessLevel.Approve,
            ["WaterMetersReadings"] = PermissionAccessLevel.Approve,
            ["PaymentsStatements"] = PermissionAccessLevel.Approve,
            ["TeamPermissions"] = PermissionAccessLevel.Approve,
            ["MessagingSmsWallet"] = PermissionAccessLevel.Approve
        }),
        new("PropertyManager", "Property Manager", PropertyRoleType.PropertyManager, "Day-to-day management of units, tenants, invoices, and SMS bills; approvals routed to Landlord.", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.Manage,
            ["TenantsLeases"] = PermissionAccessLevel.Approve,
            ["RentInvoices"] = PermissionAccessLevel.Manage,
            ["WaterMetersReadings"] = PermissionAccessLevel.Manage,
            ["PaymentsStatements"] = PermissionAccessLevel.View,
            ["TeamPermissions"] = PermissionAccessLevel.Manage,
            ["MessagingSmsWallet"] = PermissionAccessLevel.Manage
        }),
        new("Agency", "Managing Agency", PropertyRoleType.Agency, "Full operational management & tenant approvals across assigned properties.", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.Manage,
            ["TenantsLeases"] = PermissionAccessLevel.Approve,
            ["RentInvoices"] = PermissionAccessLevel.Approve,
            ["WaterMetersReadings"] = PermissionAccessLevel.Manage,
            ["PaymentsStatements"] = PermissionAccessLevel.View,
            ["TeamPermissions"] = PermissionAccessLevel.Manage,
            ["MessagingSmsWallet"] = PermissionAccessLevel.Manage
        }),
        new("Caretaker", "Caretaker", PropertyRoleType.Caretaker, "Record manual meter readings, download register, and send unit water SMS bills (cannot view money/wallet costs).", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.View,
            ["TenantsLeases"] = PermissionAccessLevel.View,
            ["RentInvoices"] = PermissionAccessLevel.None,
            ["WaterMetersReadings"] = PermissionAccessLevel.Manage,
            ["PaymentsStatements"] = PermissionAccessLevel.None,
            ["TeamPermissions"] = PermissionAccessLevel.None,
            ["MessagingSmsWallet"] = PermissionAccessLevel.View
        }),
        new("Accountant", "Accountant / Finance", PropertyRoleType.Accountant, "View and approve rent invoices, arrears, payments, statements, and SMS wallet top-ups.", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.View,
            ["TenantsLeases"] = PermissionAccessLevel.View,
            ["RentInvoices"] = PermissionAccessLevel.Approve,
            ["WaterMetersReadings"] = PermissionAccessLevel.View,
            ["PaymentsStatements"] = PermissionAccessLevel.Approve,
            ["TeamPermissions"] = PermissionAccessLevel.None,
            ["MessagingSmsWallet"] = PermissionAccessLevel.Manage
        }),
        new("Developer", "Developer / Estate Owner", PropertyRoleType.Developer, "Multi-block portfolio & meter rollout visibility with full approval rights.", new Dictionary<string, PermissionAccessLevel>
        {
            ["PropertiesUnits"] = PermissionAccessLevel.Approve,
            ["TenantsLeases"] = PermissionAccessLevel.Approve,
            ["RentInvoices"] = PermissionAccessLevel.Approve,
            ["WaterMetersReadings"] = PermissionAccessLevel.Approve,
            ["PaymentsStatements"] = PermissionAccessLevel.Approve,
            ["TeamPermissions"] = PermissionAccessLevel.Approve,
            ["MessagingSmsWallet"] = PermissionAccessLevel.Approve
        })
    ];

    public static RoleTemplateDefinition GetTemplate(string? templateKeyOrRole)
    {
        if (string.IsNullOrWhiteSpace(templateKeyOrRole))
            return Templates[0];

        var key = templateKeyOrRole.Trim();
        return Templates.FirstOrDefault(t =>
                   t.Key.Equals(key, StringComparison.OrdinalIgnoreCase) ||
                   t.DisplayName.Equals(key, StringComparison.OrdinalIgnoreCase) ||
                   (key.Equals("Property manager", StringComparison.OrdinalIgnoreCase) && t.Key == "PropertyManager"))
               ?? Templates[0];
    }

    public static string SerializeMatrix(IReadOnlyDictionary<string, PermissionAccessLevel> matrix)
    {
        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var area in Areas)
        {
            var level = matrix.TryGetValue(area.Key, out var val) ? val : PermissionAccessLevel.None;
            normalized[area.Key] = level.ToString();
        }
        return JsonSerializer.Serialize(normalized);
    }

    public static Dictionary<string, PermissionAccessLevel> DeserializeMatrix(string? json)
    {
        var result = Areas.ToDictionary(a => a.Key, _ => PermissionAccessLevel.None, StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
            return result;

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (raw != null)
            {
                foreach (var kvp in raw)
                {
                    if (Enum.TryParse<PermissionAccessLevel>(kvp.Value, true, out var level) && result.ContainsKey(kvp.Key))
                    {
                        result[kvp.Key] = level;
                    }
                }
            }
        }
        catch
        {
            // Keep safe None defaults on malformed JSON
        }
        return result;
    }

    /// <summary>
    /// Computes the SLA deadline by adding working hours (Mon-Fri, 08:00-17:00 EAT / UTC+3) to <paramref name="startUtc"/>.
    /// </summary>
    public static DateTime AddWorkingHours(DateTime startUtc, int workingHours = 48)
    {
        if (workingHours <= 0) return startUtc;

        var eatOffset = TimeSpan.FromHours(3);
        var local = startUtc.Kind == DateTimeKind.Utc ? startUtc + eatOffset : startUtc;
        var remainingMinutes = workingHours * 60;

        while (remainingMinutes > 0)
        {
            if (local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                local = local.Date.AddDays(1).AddHours(8);
                continue;
            }

            var workStart = local.Date.AddHours(8);
            var workEnd = local.Date.AddHours(17);

            if (local < workStart)
                local = workStart;
            if (local >= workEnd)
            {
                local = local.Date.AddDays(1).AddHours(8);
                continue;
            }

            var availableToday = (int)(workEnd - local).TotalMinutes;
            if (remainingMinutes <= availableToday)
            {
                local = local.AddMinutes(remainingMinutes);
                remainingMinutes = 0;
            }
            else
            {
                remainingMinutes -= availableToday;
                local = local.Date.AddDays(1).AddHours(8);
            }
        }

        return DateTime.SpecifyKind(local - eatOffset, DateTimeKind.Utc);
    }
}

public record RightsAreaDefinition(string Key, string Label, string Description);

public record RoleTemplateDefinition(
    string Key,
    string DisplayName,
    PropertyRoleType RoleType,
    string Description,
    IReadOnlyDictionary<string, PermissionAccessLevel> DefaultLevels);
