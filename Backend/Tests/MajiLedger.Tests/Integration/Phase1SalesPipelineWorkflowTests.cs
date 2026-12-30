using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Common.Interfaces;
using MajiLedger.Application.Features.SalesPipeline;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class Phase1SalesPipelineWorkflowTests
{
    private sealed class StubCurrentUser(Guid userId, string role) : ICurrentUserService
    {
        public string? UserId => userId.ToString();
        public string? Email => $"{role}@majiledger.com";
        public string? Role => role;
        public bool IsAuthenticated => true;
        public Guid? OwnerId => null;
        public Guid? TenantId => null;
        public IReadOnlyList<Guid> AuthorizedPropertyIds => [];
        public IReadOnlyList<string> Permissions => [];
        public IReadOnlyList<string> Modules => [];
        public bool IsInRole(string r) => string.Equals(r, role, StringComparison.OrdinalIgnoreCase);
        public bool HasPermission(string permission) => true;
        public bool HasModuleAccess(string module) => true;
        public bool HasPropertyAccess(Guid propertyId) => true;
    }

    private static MajiLedgerDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<MajiLedgerDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task SalesPipeline_RoutesByTerritoryAndRoundRobin_TracksSlaLoiDocumentsAndPilotTarget()
    {
        await using var db = CreateDb();
        var leadUser = ApplicationUser.Create("lead@majiledger.com", "+254700100100", "Sarah Lead", "hash", UserRole.SalesLead);
        var kiambuAgent = ApplicationUser.Create("kiambu@majiledger.com", "+254700100101", "Brian Kiambu", "hash", UserRole.SalesAgent);
        var mombasaAgent = ApplicationUser.Create("msa@majiledger.com", "+254700100102", "Amina Mombasa", "hash", UserRole.SalesAgent);
        db.ApplicationUsers.AddRange(leadUser, kiambuAgent, mombasaAgent);
        await db.SaveChangesAsync();

        var cu = new StubCurrentUser(leadUser.Id, "SalesLead");

        // Configure county territories
        await new SaveAgentTerritoryHandler(db, cu).Handle(new SaveAgentTerritoryCommand(kiambuAgent.Id, "Kiambu, Murang'a"), CancellationToken.None);
        await new SaveAgentTerritoryHandler(db, cu).Handle(new SaveAgentTerritoryCommand(mombasaAgent.Id, "Mombasa, Kilifi"), CancellationToken.None);

        // 1. Lead in Kiambu -> auto-assigned to Brian Kiambu
        var kiambuLead = await new CreateSalesLeadHandler(db, cu).Handle(
            new CreateSalesLeadCommand("Emerald Court", "Peter N", "0712100200", 80, SalesLeadSource.AgentVisit, County: "Kiambu", Area: "Ruaka", Latitude: -1.201, Longitude: 36.771),
            CancellationToken.None);
        kiambuLead.AssignedAgentUserId.Should().Be(kiambuAgent.Id);
        kiambuLead.Stage.Should().Be(SalesLeadStage.New);

        // 2. Upload LOI advances stage to LoiSigned
        var withLoi = await new UploadSalesLeadDocumentHandler(db, cu).Handle(
            new UploadSalesLeadDocumentCommand(kiambuLead.Id, "LOI", "Emerald_LOI.pdf", "data:application/pdf;base64,JVBERi0="),
            CancellationToken.None);
        withLoi.Stage.Should().Be(SalesLeadStage.LoiSigned);
        withLoi.LoiDocumentName.Should().Be("Emerald_LOI.pdf");

        // 3. Lead in Mombasa -> auto-assigned to Amina Mombasa; Lost without reason blocked
        var msaLead = await new CreateSalesLeadHandler(db, cu).Handle(
            new CreateSalesLeadCommand("Nyali Villas", "Hassan M", "0722300400", 40, SalesLeadSource.WhatsApp, County: "Mombasa", Area: "Nyali"),
            CancellationToken.None);
        msaLead.AssignedAgentUserId.Should().Be(mombasaAgent.Id);

        var lostNoReason = () => new UpdateSalesLeadStageHandler(db, cu).Handle(new UpdateSalesLeadStageCommand(msaLead.Id, SalesLeadStage.Lost, null), CancellationToken.None);
        await lostNoReason.Should().ThrowAsync<ValidationException>();

        await new UpdateSalesLeadStageHandler(db, cu).Handle(new UpdateSalesLeadStageCommand(msaLead.Id, SalesLeadStage.Lost, "Budget deferred to next quarter"), CancellationToken.None);

        // 4. Advance Kiambu lead to Live -> updates pilot 400 metrics & conversion ratios & leaderboard
        await new UpdateSalesLeadStageHandler(db, cu).Handle(new UpdateSalesLeadStageCommand(kiambuLead.Id, SalesLeadStage.Live), CancellationToken.None);

        var dash = await new GetSalesDashboardHandler(db).Handle(new GetSalesDashboardQuery(), CancellationToken.None);
        dash.PilotTargetUnits.Should().Be(400);
        dash.CommittedUnits.Should().Be(80);
        dash.LiveUnits.Should().Be(80);
        dash.PilotProgressPct.Should().Be(20.0);
        dash.LeadToLoiPct.Should().Be(50.0);
        dash.LoiToLivePct.Should().Be(100.0);
        dash.Leaderboard.First().AgentName.Should().Be("Brian Kiambu");
    }
}
