namespace MajiLedger.Application.Common.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? Email { get; }
    string? Role { get; }
    bool IsAuthenticated { get; }
    Guid? OwnerId { get; }
    Guid? TenantId { get; }
    IReadOnlyList<Guid> AuthorizedPropertyIds { get; }
    IReadOnlyList<string> Permissions { get; }
    IReadOnlyList<string> Modules { get; }
    bool IsInRole(string role);
    bool HasPermission(string permission);
    bool HasModuleAccess(string module);
    bool HasPropertyAccess(Guid propertyId);

    string? SessionJti => null;
    string? StepUpToken => null;
    string? DeviceFingerprint => null;
    string? ClientIpAddress => null;
}
