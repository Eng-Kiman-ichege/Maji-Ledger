using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Canonical human identity across MajiLedger keyed uniquely by E.164 phone number (+2547...).
/// One Person login works seamlessly across multiple roles (landlord, manager, caretaker, tenant) and properties.
/// </summary>
public class Person : AuditableEntity
{
    public string PhoneNumber { get; private set; } = default!; // Always stored as +2547... or +<country><number>
    public string FullName { get; private set; } = default!;
    public string? Email { get; private set; }
    public string? NationalId { get; private set; }
    public bool PhoneConfirmed { get; private set; }
    public DateTime? PhoneConfirmedAtUtc { get; private set; }
    public string? GoogleSubjectId { get; private set; }
    public string? AppleSubjectId { get; private set; }
    public bool ConsentAccepted { get; private set; }
    public DateTime? ConsentAcceptedAtUtc { get; private set; }
    public string? ConsentPolicyVersion { get; private set; }
    public string? ConsentWording { get; private set; }
    public bool IsActive { get; private set; } = true;

    // Navigation
    public ICollection<ApplicationUser> Users { get; private set; } = [];
    public ICollection<PropertyRole> PropertyRoles { get; private set; } = [];

    private Person() { }

    public static Person Create(
        string phoneNumberE164,
        string fullName,
        string? email = null,
        string? nationalId = null,
        bool phoneConfirmed = false,
        bool consentAccepted = false,
        string? consentPolicyVersion = null,
        string? consentWording = null,
        string? createdBy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phoneNumberE164);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        var now = DateTime.UtcNow;
        return new Person
        {
            PhoneNumber = phoneNumberE164.Trim(),
            FullName = fullName.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            PhoneConfirmed = phoneConfirmed,
            PhoneConfirmedAtUtc = phoneConfirmed ? now : null,
            ConsentAccepted = consentAccepted,
            ConsentAcceptedAtUtc = consentAccepted ? now : null,
            ConsentPolicyVersion = consentPolicyVersion,
            ConsentWording = consentWording,
            IsActive = true,
            CreatedBy = createdBy
        };
    }

    public void ConfirmPhone(DateTime utcNow)
    {
        if (!PhoneConfirmed)
        {
            PhoneConfirmed = true;
            PhoneConfirmedAtUtc = utcNow;
            MarkUpdated();
        }
    }

    public void RecordConsent(string policyVersion, string wording, DateTime utcNow)
    {
        ConsentAccepted = true;
        ConsentAcceptedAtUtc = utcNow;
        ConsentPolicyVersion = policyVersion;
        ConsentWording = wording;
        MarkUpdated();
    }

    public void UpdateContact(string fullName, string? email, string? updatedBy = null)
    {
        if (!string.IsNullOrWhiteSpace(fullName))
            FullName = fullName.Trim();
        if (!string.IsNullOrWhiteSpace(email))
            Email = email.Trim().ToLowerInvariant();
        UpdatedBy = updatedBy;
        MarkUpdated();
    }

    public void LinkGoogle(string sub) { GoogleSubjectId = sub.Trim(); MarkUpdated(); }
    public void LinkApple(string sub) { AppleSubjectId = sub.Trim(); MarkUpdated(); }
}
