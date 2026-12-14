namespace MajiLedger.Application.Common.Interfaces;

/// <summary>
/// Contract for Standard Transfer Specification (STS) token generation.
/// </summary>
public interface IStsTokenService
{
    Task<string> GenerateTokenAsync(string meterNumber, decimal units, CancellationToken cancellationToken = default);
}

public record StsVendDetailResult(
    string Token,
    string MeterCode,
    string? Tariff,
    decimal? ServiceCharge,
    decimal? VendingAmount,
    decimal? VendingQuantity,
    string Mode);

/// <summary>
/// Extended STS meter, vending, tariff, and maintenance operations supported by the official STS Water API.
/// </summary>
public interface IStsManagementService
{
    Task<StsVendDetailResult> VendDetailedAsync(string meterNumber, decimal amountOrQuantity, int vendingType, CancellationToken ct = default);
    Task<string> GetClearCreditTokenAsync(string meterNumber, CancellationToken ct = default);
    Task<string> GetClearTamperTokenAsync(string meterNumber, CancellationToken ct = default);
    Task<string> GetContractInfoRawAsync(string meterNumber, CancellationToken ct = default);
    Task<string> RegisterMeterAsync(string meterNumber, string customerName, string? address = null, string? useTypeId = null, CancellationToken ct = default);
    Task<string> GetUseTypesRawAsync(CancellationToken ct = default);
    Task<string> AddUseTypeAsync(string useTypeId, string useTypeName, decimal price, decimal vat, CancellationToken ct = default);
    Task<string> UpdateUseTypeAsync(string useTypeId, decimal price, decimal vat, CancellationToken ct = default);
    Task<string> DeleteUseTypeAsync(string useTypeId, CancellationToken ct = default);
}
