using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Common;
using StoreFlow.Application.Sales;
using StoreFlow.Desktop.Localization;
using StoreFlow.Desktop.ViewModels;
using StoreFlow.Domain.Enumerations;
using StoreFlow.Domain.Money;
using Shouldly;

namespace StoreFlow.Desktop.Tests;

/// <summary>
/// The sales register opens on the whole history, so it asks for a bounded number of documents and
/// says so when the history goes further back than the screen draws.
/// </summary>
public sealed class SalesRegisterLimitTests
{
    [Fact]
    public async Task A_register_longer_than_the_screen_draws_shows_the_newest_and_says_so()
    {
        var list = new FakeList(SalesViewModel.MaxDocuments + 1);
        SalesViewModel viewModel = Create(list);

        await viewModel.RefreshAsync(CancellationToken.None);

        viewModel.Documents.Count.ShouldBe(SalesViewModel.MaxDocuments);
        viewModel.Documents[0].Number.ShouldBe("INV-1");
        viewModel.StatusMessage.ShouldBe($"{StringKeys.SalesShowingNewest}:{SalesViewModel.MaxDocuments}");
    }

    [Fact]
    public async Task The_register_asks_for_one_more_than_it_draws_so_it_can_tell()
    {
        var list = new FakeList(3);
        SalesViewModel viewModel = Create(list);

        await viewModel.RefreshAsync(CancellationToken.None);

        list.LastLimit.ShouldBe(SalesViewModel.MaxDocuments + 1);
    }

    [Fact]
    public async Task A_short_register_shows_everything_and_says_nothing()
    {
        var list = new FakeList(3);
        SalesViewModel viewModel = Create(list);

        await viewModel.RefreshAsync(CancellationToken.None);

        viewModel.Documents.Count.ShouldBe(3);
        viewModel.StatusMessage.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_register_of_exactly_the_screens_size_is_not_called_cut()
    {
        var list = new FakeList(SalesViewModel.MaxDocuments);
        SalesViewModel viewModel = Create(list);

        await viewModel.RefreshAsync(CancellationToken.None);

        viewModel.Documents.Count.ShouldBe(SalesViewModel.MaxDocuments);
        viewModel.StatusMessage.ShouldBeEmpty();
    }

    private static SalesViewModel Create(FakeList list) =>
        new(
            list,
            new FailingInvoice(),
            new FailingReturn(),
            new NoCashiers(),
            null!,
            null!,
            null!,
            new EchoStrings(),
            new LanguageService());

    private sealed class FakeList(int count)
        : IQueryHandler<ListSalesRegisterQuery, Result<IReadOnlyList<SalesRegisterRow>>>
    {
        public int? LastLimit { get; private set; }

        public Task<Result<IReadOnlyList<SalesRegisterRow>>> HandleAsync(
            ListSalesRegisterQuery query,
            CancellationToken cancellationToken)
        {
            LastLimit = query.Filter.Limit;

            // The handler honours the limit, as the real one does.
            int take = Math.Min(count, query.Filter.Limit ?? count);

            IReadOnlyList<SalesRegisterRow> rows = Enumerable.Range(1, take)
                .Select(index => new SalesRegisterRow(
                    index,
                    $"INV-{index}",
                    SalesDocumentKind.Invoice,
                    DocumentStatus.Posted,
                    new DateOnly(2026, 1, 1),
                    new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
                    "Cashier",
                    new Money(10m),
                    Money.Zero,
                    1,
                    0,
                    null))
                .ToList();

            return Task.FromResult(Result<IReadOnlyList<SalesRegisterRow>>.Success(rows));
        }
    }

    private sealed class FailingInvoice : IQueryHandler<GetSalesInvoiceQuery, Result<SalesInvoiceDetails>>
    {
        public Task<Result<SalesInvoiceDetails>> HandleAsync(
            GetSalesInvoiceQuery query,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<SalesInvoiceDetails>.Failure(SalesErrorCodes.InvoiceNotFound, "Not found."));
    }

    private sealed class FailingReturn : IQueryHandler<GetSalesReturnQuery, Result<SalesReturnDetails>>
    {
        public Task<Result<SalesReturnDetails>> HandleAsync(
            GetSalesReturnQuery query,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<SalesReturnDetails>.Failure(SalesErrorCodes.InvoiceNotFound, "Not found."));
    }

    private sealed class NoCashiers : IQueryHandler<ListSalesCashiersQuery, Result<IReadOnlyList<SalesCashierOption>>>
    {
        public Task<Result<IReadOnlyList<SalesCashierOption>>> HandleAsync(
            ListSalesCashiersQuery query,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<IReadOnlyList<SalesCashierOption>>.Success([]));
    }

    private sealed class EchoStrings : IStrings
    {
        public string this[string key] => key;

        public string Format(string key, params object?[] arguments) =>
            $"{key}:{string.Join(",", arguments)}";
    }
}
