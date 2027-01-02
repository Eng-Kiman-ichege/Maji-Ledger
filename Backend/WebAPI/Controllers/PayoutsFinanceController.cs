using System.Text;
using MajiLedger.Application.Features.Finance;
using MajiLedger.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MajiLedger.WebAPI.Controllers;

[ApiController]
[Route("api/v1/finance/payouts")]
[Produces("application/json")]
[Authorize]
public class PayoutsFinanceController(ISender sender) : ControllerBase
{
    [HttpGet("overview")]
    [ProducesResponseType(typeof(PayoutOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview([FromQuery] Guid? propertyId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetPayoutFinanceOverviewQuery(propertyId), ct));

    [HttpGet("contracts/{propertyId:guid}")]
    [ProducesResponseType(typeof(ManagementContractDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetContract(Guid propertyId, CancellationToken ct)
        => Ok(await sender.Send(new GetManagementContractQuery(propertyId), ct));

    public record SaveContractBody(
        Guid PropertyId,
        ManagementContractType ContractType,
        decimal CommissionPercent,
        int RemittanceDayOfMonth,
        decimal ExpenseApprovalLimitKes,
        string? ContractFileName = null,
        string? ContractFileDataUrl = null,
        string? Notes = null,
        ManagementCommissionType CommissionModel = ManagementCommissionType.Percentage,
        decimal FixedCommissionAmountKes = 0m);

    [HttpPost("contracts")]
    [ProducesResponseType(typeof(ManagementContractDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveContract([FromBody] SaveContractBody body, CancellationToken ct)
        => Ok(await sender.Send(new SaveManagementContractCommand(
            body.PropertyId, body.ContractType, body.CommissionPercent,
            body.RemittanceDayOfMonth, body.ExpenseApprovalLimitKes,
            body.ContractFileName, body.ContractFileDataUrl, body.Notes,
            body.CommissionModel, body.FixedCommissionAmountKes), ct));

    public record SubmitExpenseBody(
        Guid PropertyId,
        Guid? ApartmentId,
        Guid? MaintenanceRequestId,
        string Category,
        string Description,
        decimal AmountKes,
        DateTime ExpenseDateUtc,
        string? ReceiptFileName = null,
        string? ReceiptDataUrl = null);

    [HttpPost("expenses")]
    [ProducesResponseType(typeof(PropertyExpenseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitExpense([FromBody] SubmitExpenseBody body, CancellationToken ct)
    {
        var dto = await sender.Send(new SubmitPropertyExpenseCommand(
            body.PropertyId, body.ApartmentId, body.MaintenanceRequestId,
            body.Category, body.Description, body.AmountKes,
            body.ExpenseDateUtc, body.ReceiptFileName, body.ReceiptDataUrl), ct);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    public record ReviewExpenseBody(bool Approve, string? RejectionReason = null);

    [HttpPost("expenses/{id:guid}/review")]
    [ProducesResponseType(typeof(PropertyExpenseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewExpense(Guid id, [FromBody] ReviewExpenseBody body, CancellationToken ct)
        => Ok(await sender.Send(new ReviewPropertyExpenseCommand(id, body.Approve, body.RejectionReason), ct));

    public record GenerateStatementBody(Guid PropertyId, string BillingPeriod);

    [HttpPost("remittances/generate")]
    [ProducesResponseType(typeof(OwnerRemittanceStatementDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateRemittance([FromBody] GenerateStatementBody body, CancellationToken ct)
        => Ok(await sender.Send(new GenerateOwnerRemittanceStatementCommand(body.PropertyId, body.BillingPeriod), ct));

    public record MarkPaidBody(string PaymentReference, string? Notes = null);

    [HttpPost("remittances/{id:guid}/mark-paid")]
    [ProducesResponseType(typeof(OwnerRemittanceStatementDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkRemittancePaid(Guid id, [FromBody] MarkPaidBody body, CancellationToken ct)
        => Ok(await sender.Send(new MarkRemittanceStatementPaidCommand(id, body.PaymentReference, body.Notes), ct));

    public record RunPayoutsBody(Guid? PropertyId = null, bool IncludeOption2Collections = true, bool IncludeCaretakerRewards = true);

    [HttpPost("run")]
    [ProducesResponseType(typeof(PayoutBatchDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RunScheduledPayouts([FromBody] RunPayoutsBody? body, CancellationToken ct)
        => Ok(await sender.Send(new RunScheduledPayoutsCommand(
            body?.PropertyId,
            body?.IncludeOption2Collections ?? true,
            body?.IncludeCaretakerRewards ?? true), ct));

    [HttpGet("export/dataset")]
    [ProducesResponseType(typeof(AccountantExportDatasetDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportDataset([FromQuery] Guid? propertyId = null, [FromQuery] string? billingPeriod = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetAccountantExportDatasetQuery(propertyId, billingPeriod), ct));

    [HttpGet("export/csv")]
    public async Task<IActionResult> ExportCsv([FromQuery] Guid? propertyId = null, [FromQuery] string? billingPeriod = null, CancellationToken ct = default)
    {
        var data = await sender.Send(new GetAccountantExportDatasetQuery(propertyId, billingPeriod), ct);
        var sb = new StringBuilder();
        sb.AppendLine("Type,Reference,Property,PeriodOrUnit,GrossKes,DeductionsOrFeeKes,NetKes,Status,ExternalRef");
        foreach (var r in data.Remittances)
            sb.AppendLine($"Remittance,\"{r.StatementReference}\",\"{r.PropertyName}\",\"{r.BillingPeriod}\",{r.GrossRentCollectedKes + r.LandlordWaterNetShareKes:F2},{r.ManagementCommissionKes + r.ApprovedExpensesKes:F2},{r.NetRemittanceDueKes:F2},\"{r.Status}\",\"{r.PaymentReference}\"");
        foreach (var w in data.WaterCommissions)
            sb.AppendLine($"WaterCommission,\"{w.ProviderRef}\",\"{w.PropertyName}\",\"{w.UnitNumber}\",{w.GrossAmountKes:F2},{w.SpaceKcCommissionKes:F2},{w.LandlordNetShareKes:F2},\"{w.SettlementStatus}\",\"{w.MeterAgreementReference}\"");
        foreach (var e in data.Expenses)
            sb.AppendLine($"Expense,\"{e.Category}\",\"{e.PropertyName}\",\"{e.UnitNumber}\",{e.AmountKes:F2},0.00,{e.AmountKes:F2},\"{e.Status}\",\"{e.SubmittedByName}\"");

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return File(bytes, "text/csv", $"majiledger-accountant-export-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("commissions")]
    [ProducesResponseType(typeof(CommissionLedgerDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCommissions(
        [FromQuery] string? billingPeriod = null,
        [FromQuery] Guid? propertyId = null,
        CancellationToken ct = default)
        => Ok(await sender.Send(new GetCommissionLedgerQuery(billingPeriod, propertyId), ct));

    [HttpGet("how-you-get-paid")]
    [ProducesResponseType(typeof(ManagerPayoutProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetManagerPayoutProfile(CancellationToken ct = default)
        => Ok(await sender.Send(new GetManagerPayoutProfileQuery(), ct));

    public record SaveManagerPayoutBody(
        string PayoutMethod,
        string? BankName,
        string? AccountNumber,
        string? AccountReference,
        string? BeneficiaryName,
        PayoutFrequency PayoutSchedule,
        int PayoutDayOfMonth);

    [HttpPut("how-you-get-paid")]
    [ProducesResponseType(typeof(ManagerPayoutProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveManagerPayoutProfile([FromBody] SaveManagerPayoutBody body, CancellationToken ct = default)
        => Ok(await sender.Send(new SaveManagerPayoutProfileCommand(
            body.PayoutMethod, body.BankName, body.AccountNumber,
            body.AccountReference, body.BeneficiaryName,
            body.PayoutSchedule, body.PayoutDayOfMonth), ct));
}
