using MajiLedger.Domain.Common;
using MajiLedger.Domain.Enums;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Links a <see cref="Person"/> to a <see cref="Property"/> within an <see cref="Account"/> with a
/// structured role template or custom granular permissions across all 7 MajiLedger rights areas.
/// </summary>
public class PropertyRole : AuditableEntity
{
    public Guid AccountId { get; private set; }
    public Guid PropertyId { get; private set; }
    public Guid PersonId { get; private set; }
    public Guid? ApplicationUserId { get; private set; }
    public PropertyRoleType RoleType { get; private set; }
    public string RoleName { get; private set; } = default!;
    public string? TemplateKey { get; private set; }
    public string PermissionMatrixJson { get; private set; } = "{}";
    public PropertyRoleStatus Status { get; private set; } = PropertyRoleStatus.Active;
    public string? InviteToken { get; private set; }
    public DateTime? AcceptedAtUtc { get; private set; }

    // Navigation
    public Account Account { get; private set; } = default!;
    public Property Property { get; private set; } = default!;
    public Person Person { get; private set; } = default!;
    public ApplicationUser? ApplicationUser { get; private set; }

    private PropertyRole() { }

    public static PropertyRole CreateActive(
        Guid accountId,
        Guid propertyId,
        Guid personId,
        Guid? applicationUserId,
        PropertyRoleType roleType,
        string roleName,
        string? templateKey,
        string permissionMatrixJson,
        string? createdBy = null)
    {
        return new PropertyRole
        {
            AccountId = accountId,
            PropertyId = propertyId,
            PersonId = personId,
            ApplicationUserId = applicationUserId,
            RoleType = roleType,
            RoleName = roleName.Trim(),
            TemplateKey = templateKey,
            PermissionMatrixJson = string.IsNullOrWhiteSpace(permissionMatrixJson) ? "{}" : permissionMatrixJson,
            Status = PropertyRoleStatus.Active,
            AcceptedAtUtc = DateTime.UtcNow,
            CreatedBy = createdBy
        };
    }

    public static PropertyRole CreateInvite(
        Guid accountId,
        Guid propertyId,
        Guid personId,
        Guid? applicationUserId,
        PropertyRoleType roleType,
        string roleName,
        string? templateKey,
        string permissionMatrixJson,
        string inviteToken,
        string? createdBy = null)
    {
        return new PropertyRole
        {
            AccountId = accountId,
            PropertyId = propertyId,
            PersonId = personId,
            ApplicationUserId = applicationUserId,
            RoleType = roleType,
            RoleName = roleName.Trim(),
            TemplateKey = templateKey,
            PermissionMatrixJson = string.IsNullOrWhiteSpace(permissionMatrixJson) ? "{}" : permissionMatrixJson,
            Status = PropertyRoleStatus.Invited,
            InviteToken = inviteToken,
            CreatedBy = createdBy
        };
    }

    public void Accept(Guid? applicationUserId = null)
    {
        Status = PropertyRoleStatus.Active;
        AcceptedAtUtc = DateTime.UtcNow;
        if (applicationUserId.HasValue)
            ApplicationUserId = applicationUserId.Value;
        MarkUpdated();
    }

    public void UpdatePermissions(string roleName, string? templateKey, string matrixJson, string updatedBy)
    {
        RoleName = roleName.Trim();
        TemplateKey = templateKey;
        PermissionMatrixJson = matrixJson;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void Revoke(string updatedBy)
    {
        Status = PropertyRoleStatus.Revoked;
        UpdatedBy = updatedBy;
        MarkUpdated();
    }
}
