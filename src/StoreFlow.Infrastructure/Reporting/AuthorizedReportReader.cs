using StoreFlow.Application.Authorization;
using StoreFlow.Application.Common;
using StoreFlow.Application.Reporting;
using StoreFlow.Domain.Authorization;

namespace StoreFlow.Infrastructure.Reporting;

/// <summary>
/// The report reader the screens are given: every report asks for
/// <see cref="Permission.ReportView"/> before anything is read.
/// </summary>
/// <remarks>
/// <para>The check stands in front of the reader and not inside it, because the dashboard takes its
/// money from the same reader and is open to roles that may not run a report.</para>
/// </remarks>
public sealed class AuthorizedReportReader(
    IReportReader reader,
    IAuthorizationService authorization) : IReportReader
{
    /// <inheritdoc />
    public Task<IReadOnlyList<DailySalesRow>> ReadDailySalesAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadDailySalesAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<SalesByProductRow>> ReadSalesByProductAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadSalesByProductAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BestSellerRow>> ReadBestSellersAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadBestSellersAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<StockOnHandRow>> ReadStockOnHandAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadStockOnHandAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<StockValuationRow>> ReadStockValuationAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadStockValuationAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<StockMovementsReport> ReadStockMovementsAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadStockMovementsAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<PurchaseBySupplierRow>> ReadPurchasesBySupplierAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadPurchasesBySupplierAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<ProfitAndLossReport> ReadProfitAndLossAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadProfitAndLossAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<CashierPerformanceRow>> ReadCashierPerformanceAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadCashierPerformanceAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ReturnsRow>> ReadReturnsAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadReturnsAsync(filter, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<CashierShiftRow>> ReadCashierShiftsAsync(
        ReportFilter filter,
        CancellationToken cancellationToken = default) =>
        GuardedAsync(() => reader.ReadCashierShiftsAsync(filter, cancellationToken), cancellationToken);

    private async Task<T> GuardedAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        Result permitted = await authorization.RequireAsync(Permission.ReportView, cancellationToken);

        if (permitted.IsFailure)
        {
            throw new PermissionDeniedException(permitted.Error);
        }

        return await read();
    }
}
