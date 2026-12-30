using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Saved account-level custom role template storing granular 4-level access across the 7 MajiLedger rights areas.
/// </summary>
public class CustomRoleDefinition : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public string PermissionMatrixJson { get; private set; } = "{}";
    public bool IsActive { get; private set; } = true;

    public Account Account { get; private set; } = default!;

    private CustomRoleDefinition() { }

    public static CustomRoleDefinition Create(
        Guid accountId,
        string name,
        string? description,
        string permissionMatrixJson,
        string? createdBy = null)
    {
        return new CustomRoleDefinition
        {
            AccountId = accountId,
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            PermissionMatrixJson = string.IsNullOrWhiteSpace(permissionMatrixJson) ? "{}" : permissionMatrixJson,
            IsActive = true,
            CreatedBy = createdBy
        };
    }

    public void Update(string name, string? description, string permissionMatrixJson, string updatedBy)
    {
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        PermissionMatrixJson = string.IsNullOrWhiteSpace(permissionMatrixJson) ? "{}" : permissionMatrixJson;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
