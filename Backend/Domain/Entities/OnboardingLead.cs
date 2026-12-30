using MajiLedger.Domain.Common;

namespace MajiLedger.Domain.Entities;

/// <summary>
/// Stores one-time verification codes for public sign-up flows without exposing raw codes in persistence.
/// </summary>
public class PhoneOtpChallenge : BaseEntity
{
    public string PhoneNormalized { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public string Purpose { get; private set; } = "Onboarding";
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? VerifiedAtUtc { get; private set; }
    public DateTime? ConsumedAtUtc { get; private set; }
    public int AttemptCount { get; private set; }

    private PhoneOtpChallenge() { }

    public static PhoneOtpChallenge Create(string phoneNormalized, string codeHash, DateTime expiresAtUtc, string purpose = "Onboarding")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phoneNormalized);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        return new PhoneOtpChallenge
        {
            Id = Guid.NewGuid(),
            PhoneNormalized = phoneNormalized,
            CodeHash = codeHash,
            Purpose = purpose,
            ExpiresAtUtc = expiresAtUtc,
            AttemptCount = 0
        };
    }

    public bool IsExpired(DateTime utcNow) => utcNow > ExpiresAtUtc;
    public bool IsVerified => VerifiedAtUtc.HasValue;
    public bool IsConsumed => ConsumedAtUtc.HasValue;

    public void RegisterFailedAttempt()
    {
        AttemptCount++;
        MarkUpdated();
    }

    public void MarkVerified(DateTime utcNow)
    {
        VerifiedAtUtc = utcNow;
        MarkUpdated();
    }

    public void MarkConsumed(DateTime utcNow)
    {
        ConsumedAtUtc = utcNow;
        MarkUpdated();
    }
}

/// <summary>
/// Captures a completed 3-step Get Started Free submission including optional caretaker referral & GPS coordinates.
/// </summary>
public class OnboardingSubmission : BaseEntity
{
    // Step 1 — About you
    public string ApplicantRole { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? LandlordName { get; private set; }
    public string? LandlordPhone { get; private set; }
    public bool PhoneVerified { get; private set; }
    public Guid? OtpChallengeId { get; private set; }

    // Step 2 — Your building
    public string PropertyName { get; private set; } = string.Empty;
    public string Location { get; private set; } = string.Empty;
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public string? GoogleMapsUrl { get; private set; }
    public int UnitCount { get; private set; }
    public string BuildingType { get; private set; } = string.Empty;
    public string CurrentWaterBilling { get; private set; } = string.Empty;
    public string WaterSource { get; private set; } = string.Empty;

    // Step 3 — What you need & consent snapshot
    public string NeedsCsv { get; private set; } = string.Empty;
    public string BestTimeToReach { get; private set; } = string.Empty;
    public bool ConsentAccepted { get; private set; }
    public DateTime? ConsentAcceptedAtUtc { get; private set; }
    public string? ConsentPolicyVersion { get; private set; }
    public string? ConsentWording { get; private set; }

    // Provisioned entities & notification trace
    public Guid? CreatedAccountId { get; private set; }
    public Guid? CreatedPersonId { get; private set; }
    public Guid? CreatedUserId { get; private set; }
    public Guid? CreatedOwnerId { get; private set; }
    public Guid? CreatedPropertyId { get; private set; }
    public Guid? CreatedSalesLeadId { get; private set; }
    public bool IsDuplicatePropertyFlagged { get; private set; }
    public string SalesNotificationStatus { get; private set; } = "Pending";

    private OnboardingSubmission() { }

    public static OnboardingSubmission Create(
        string applicantRole,
        string fullName,
        string phoneNumber,
        string email,
        string? landlordName,
        string? landlordPhone,
        bool phoneVerified,
        Guid? otpChallengeId,
        string propertyName,
        string location,
        double? latitude,
        double? longitude,
        string? googleMapsUrl,
        int unitCount,
        string buildingType,
        string currentWaterBilling,
        string waterSource,
        string needsCsv,
        string bestTimeToReach,
        bool consentAccepted,
        string? consentPolicyVersion = null,
        string? consentWording = null)
    {
        return new OnboardingSubmission
        {
            Id = Guid.NewGuid(),
            ApplicantRole = applicantRole.Trim(),
            FullName = fullName.Trim(),
            PhoneNumber = phoneNumber.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            LandlordName = string.IsNullOrWhiteSpace(landlordName) ? null : landlordName.Trim(),
            LandlordPhone = string.IsNullOrWhiteSpace(landlordPhone) ? null : landlordPhone.Trim(),
            PhoneVerified = phoneVerified,
            OtpChallengeId = otpChallengeId,
            PropertyName = propertyName.Trim(),
            Location = location.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            GoogleMapsUrl = string.IsNullOrWhiteSpace(googleMapsUrl) ? null : googleMapsUrl.Trim(),
            UnitCount = unitCount,
            BuildingType = buildingType.Trim(),
            CurrentWaterBilling = currentWaterBilling.Trim(),
            WaterSource = waterSource.Trim(),
            NeedsCsv = needsCsv.Trim(),
            BestTimeToReach = bestTimeToReach.Trim(),
            ConsentAccepted = consentAccepted,
            ConsentAcceptedAtUtc = consentAccepted ? DateTime.UtcNow : null,
            ConsentPolicyVersion = string.IsNullOrWhiteSpace(consentPolicyVersion) ? null : consentPolicyVersion.Trim(),
            ConsentWording = string.IsNullOrWhiteSpace(consentWording) ? null : consentWording.Trim()
        };
    }

    public void AttachProvisionedAccount(
        Guid userId,
        Guid? ownerId,
        Guid? propertyId,
        string salesNotificationStatus,
        Guid? accountId = null,
        Guid? personId = null,
        Guid? salesLeadId = null,
        bool isDuplicateFlagged = false)
    {
        CreatedUserId = userId;
        CreatedOwnerId = ownerId;
        CreatedPropertyId = propertyId;
        CreatedAccountId = accountId;
        CreatedPersonId = personId;
        CreatedSalesLeadId = salesLeadId;
        IsDuplicatePropertyFlagged = isDuplicateFlagged;
        SalesNotificationStatus = salesNotificationStatus;
        MarkUpdated();
    }
}
