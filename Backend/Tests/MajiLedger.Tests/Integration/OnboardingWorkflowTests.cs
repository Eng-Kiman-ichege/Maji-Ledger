using System.Text.RegularExpressions;
using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.Onboarding;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class OnboardingWorkflowTests
{
    private sealed class CapturingSmsGateway : ISmsGatewayService
    {
        public List<(string Phone, string Message)> Sent { get; } = [];

        public Task<string> SendSmsAsync(string recipientPhone, string message, CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientPhone, message));
            return Task.FromResult($"SMS-{Sent.Count}");
        }
    }

    private static MajiLedgerDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<MajiLedgerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MajiLedgerDbContext(opts);
    }

    [Fact]
    public async Task OnboardingFlow_SendOtpVerifyAndSubmit_CreatesAccountPropertyAndDispatchesSms()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();

        // Seed an admin so AppNotification is also persisted
        db.ApplicationUsers.Add(ApplicationUser.Create(
            "admin@majiledger.com", "254700000001", "Admin", hasher.HashPassword("Pass123!"), UserRole.Admin));
        await db.SaveChangesAsync();

        var sendHandler = new SendOnboardingOtpHandler(db, sms);
        var otpRes = await sendHandler.Handle(new SendOnboardingOtpCommand("0712345678"), CancellationToken.None);

        otpRes.Sent.Should().BeTrue();
        otpRes.NormalizedPhone.Should().Be("254712345678");
        sms.Sent.Should().ContainSingle();

        var codeMatch = Regex.Match(sms.Sent[0].Message, @"\b(\d{6})\b");
        codeMatch.Success.Should().BeTrue();
        var otpCode = codeMatch.Groups[1].Value;

        var verifyHandler = new VerifyOnboardingOtpHandler(db);
        var verifyRes = await verifyHandler.Handle(new VerifyOnboardingOtpCommand("0712345678", otpCode), CancellationToken.None);
        verifyRes.Verified.Should().BeTrue();

        var submitHandler = new SubmitOnboardingHandler(db, hasher, sms);
        var submitRes = await submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Landlord",
            FullName: "Jane Wanjiku",
            PhoneNumber: "0712345678",
            Email: "jane@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: verifyRes.VerificationToken,
            PropertyName: "Sunrise Apartments",
            Location: "Kilimani, Nairobi",
            Latitude: null,
            Longitude: null,
            GoogleMapsUrl: "https://www.google.com/maps/@-1.2921,36.8219,17z",
            UnitCount: 24,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "Borehole",
            Needs: ["Prepaid water meters"],
            BestTimeToReach: "Morning",
            ConsentAccepted: true,
            SiteOriginUrl: "https://app.majiledger.com"), CancellationToken.None);

        submitRes.Email.Should().Be("jane@example.com");
        submitRes.LoginSmsSent.Should().BeTrue();

        var createdUser = await db.ApplicationUsers.FirstOrDefaultAsync(u => u.Id == submitRes.UserId);
        createdUser.Should().NotBeNull();
        createdUser!.Role.Should().Be(UserRole.Owner);

        var createdProp = await db.Properties.FirstOrDefaultAsync(p => p.Id == submitRes.PropertyId);
        createdProp.Should().NotBeNull();
        createdProp!.Name.Should().Be("Sunrise Apartments");

        var submission = await db.OnboardingSubmissions.FirstOrDefaultAsync(s => s.Id == submitRes.SubmissionId);
        submission.Should().NotBeNull();
        submission!.Latitude.Should().BeApproximately(-1.2921, 0.0001);
        submission.Longitude.Should().BeApproximately(36.8219, 0.0001);
        submission.PhoneVerified.Should().BeTrue();

        // Welcome SMS sent with /login link
        sms.Sent.Should().HaveCount(2);
        sms.Sent[1].Message.Should().Contain("/login").And.Contain("jane@example.com");

        // Admin in-app notification created
        (await db.AppNotifications.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task OnboardingSubmit_CaretakerWithoutLandlordDetails_ThrowsValidationException()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();

        var sendHandler = new SendOnboardingOtpHandler(db, sms);
        await sendHandler.Handle(new SendOnboardingOtpCommand("0712345679"), CancellationToken.None);
        var otpCode = Regex.Match(sms.Sent[0].Message, @"\b(\d{6})\b").Groups[1].Value;

        var verifyRes = await new VerifyOnboardingOtpHandler(db)
            .Handle(new VerifyOnboardingOtpCommand("0712345679", otpCode), CancellationToken.None);

        var submitHandler = new SubmitOnboardingHandler(db, hasher, sms);
        var act = () => submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Caretaker",
            FullName: "Peter Kamau",
            PhoneNumber: "0712345679",
            Email: "peter@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: verifyRes.VerificationToken,
            PropertyName: "Block B",
            Location: "Ruaka",
            Latitude: -1.21,
            Longitude: 36.78,
            GoogleMapsUrl: null,
            UnitCount: 16,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "County supply",
            Needs: ["Prepaid water meters"],
            BestTimeToReach: "Afternoon",
            ConsentAccepted: true), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>().WithMessage("*Landlord or manager*");
    }

    [Fact]
    public async Task OnboardingFlow_InternationalPhoneAndStructuredCounty_PersistsCountyTownAndNormalizedPhone()
    {
        await using var db = CreateDb();
        var sms = new CapturingSmsGateway();
        var hasher = new PasswordHasher();

        var sendHandler = new SendOnboardingOtpHandler(db, sms);
        var otpRes = await sendHandler.Handle(new SendOnboardingOtpCommand("+256772123456"), CancellationToken.None);

        otpRes.Sent.Should().BeTrue();
        otpRes.NormalizedPhone.Should().Be("256772123456");

        var otpCode = Regex.Match(sms.Sent[0].Message, @"\b(\d{6})\b").Groups[1].Value;
        var verifyRes = await new VerifyOnboardingOtpHandler(db)
            .Handle(new VerifyOnboardingOtpCommand("+256772123456", otpCode), CancellationToken.None);

        var submitHandler = new SubmitOnboardingHandler(db, hasher, sms);
        var submitRes = await submitHandler.Handle(new SubmitOnboardingCommand(
            Role: "Landlord",
            FullName: "Samuel Okello",
            PhoneNumber: "+256772123456",
            Email: "samuel@example.com",
            LandlordName: null,
            LandlordPhone: null,
            VerificationToken: verifyRes.VerificationToken,
            PropertyName: "Acacia Heights",
            Location: "",
            Latitude: null,
            Longitude: null,
            GoogleMapsUrl: null,
            UnitCount: 18,
            BuildingType: "Apartments",
            CurrentWaterBilling: "Manual meter readings",
            WaterSource: "County supply",
            Needs: ["Prepaid water meters"],
            BestTimeToReach: "Morning",
            ConsentAccepted: true,
            SiteOriginUrl: "https://maji-ledger.vercel.app",
            Country: "Kenya",
            County: "Kiambu",
            SubCounty: "Ruiru",
            Area: "Membley Estate"), CancellationToken.None);

        var prop = await db.Properties.FirstOrDefaultAsync(p => p.Id == submitRes.PropertyId);
        prop.Should().NotBeNull();
        prop!.County.Should().Be("Kiambu");
        prop.Town.Should().Be("Ruiru");
        prop.PhysicalAddress.Should().Contain("Membley Estate").And.Contain("Ruiru").And.Contain("Kiambu");
    }
}
