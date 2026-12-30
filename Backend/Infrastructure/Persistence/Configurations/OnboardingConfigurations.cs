using MajiLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MajiLedger.Infrastructure.Persistence.Configurations;

public class OnboardingConfigurations :
    IEntityTypeConfiguration<PhoneOtpChallenge>,
    IEntityTypeConfiguration<OnboardingSubmission>
{
    public void Configure(EntityTypeBuilder<PhoneOtpChallenge> b)
    {
        b.ToTable("PhoneOtpChallenges");
        b.HasKey(x => x.Id);
        b.Property(x => x.PhoneNormalized).HasMaxLength(20).IsRequired();
        b.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(50).IsRequired();
        b.Property(x => x.ExpiresAtUtc).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.PhoneNormalized, x.CreatedAt })
            .HasDatabaseName("IX_PhoneOtpChallenges_Phone_CreatedAt");
    }

    public void Configure(EntityTypeBuilder<OnboardingSubmission> b)
    {
        b.ToTable("OnboardingSubmissions");
        b.HasKey(x => x.Id);
        b.Property(x => x.ApplicantRole).HasMaxLength(50).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.PhoneNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320).IsRequired();
        b.Property(x => x.LandlordName).HasMaxLength(200);
        b.Property(x => x.LandlordPhone).HasMaxLength(20);
        b.Property(x => x.PropertyName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Location).HasMaxLength(300).IsRequired();
        b.Property(x => x.GoogleMapsUrl).HasMaxLength(500);
        b.Property(x => x.BuildingType).HasMaxLength(80).IsRequired();
        b.Property(x => x.CurrentWaterBilling).HasMaxLength(80).IsRequired();
        b.Property(x => x.WaterSource).HasMaxLength(80).IsRequired();
        b.Property(x => x.NeedsCsv).HasMaxLength(300).IsRequired();
        b.Property(x => x.BestTimeToReach).HasMaxLength(60).IsRequired();
        b.Property(x => x.ConsentPolicyVersion).HasMaxLength(60);
        b.Property(x => x.ConsentWording).HasMaxLength(1000);
        b.Property(x => x.SalesNotificationStatus).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.Email).HasDatabaseName("IX_OnboardingSubmissions_Email");
        b.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_OnboardingSubmissions_CreatedAt");
    }
}
