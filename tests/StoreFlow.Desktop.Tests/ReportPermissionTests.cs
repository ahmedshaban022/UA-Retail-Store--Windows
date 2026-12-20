using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Authorization;
using StoreFlow.Application.Common;
using StoreFlow.Application.Reporting;
using StoreFlow.Application.Sales;
using StoreFlow.Desktop.Composition;
using StoreFlow.Desktop.Localization;
using StoreFlow.Desktop.ViewModels;
using StoreFlow.Domain.Authorization;
using StoreFlow.Domain.Entities;
using StoreFlow.Infrastructure;
using StoreFlow.Infrastructure.Persistence;
using StoreFlow.Infrastructure.Theming;

namespace StoreFlow.Desktop.Tests;

/// <summary>
/// Who may read the shop's figures. The readers are taken from the composition root the shop runs,
/// and the roles are the ones the database is seeded with, so what is proved here is what a
/// signed-in person really gets.
/// </summary>
public sealed class ReportPermissionTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "storeflow-perm-" + Guid.NewGuid().ToString("N"));

    private ServiceProvider _provider = null!;

    public async Task InitializeAsync()
    {
        var paths = new AppPaths(_root);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.DatabasePath)!);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStoreFlowServices(paths, BuiltInThemes.Light);
        _provider = services.BuildServiceProvider();

        await _provider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_cashier_is_refused_every_report()
    {
        await SignInAsync("cashier");

        foreach ((string name, Func<Task> read) in EveryReport())
        {
            PermissionDeniedException refused = await Should.ThrowAsync<PermissionDeniedException>(read, name);

            refused.Code.ShouldBe(AuthorizationService.NotAuthorizedCode, name);
        }
    }

    [Fact]
    public async Task A_manager_reads_every_report()
    {
        await SignInAsync("manager");

        foreach ((string name, Func<Task> read) in EveryReport())
        {
            await Should.NotThrowAsync(read, name);
        }
    }

    [Fact]
    public async Task Nobody_signed_in_reads_neither_the_reports_nor_the_dashboard()
    {
        foreach ((string name, Func<Task> read) in EveryReport())
        {
            await Should.ThrowAsync<PermissionDeniedException>(read, name);
        }

        PermissionDeniedException refused = await Should.ThrowAsync<PermissionDeniedException>(
            () => ReadDashboardAsync());

        refused.Code.ShouldBe(AuthorizationService.NotAuthenticatedCode);
    }

    [Fact]
    public async Task A_cashier_still_reads_the_dashboard()
    {
        // The cashier holds the dashboard permission and not the report permission, and the
        // dashboard takes its money from the report reader. Guarding the one must not shut the other.
        await SignInAsync("cashier");

        DashboardSnapshot snapshot = await ReadDashboardAsync();

        snapshot.InvoiceCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_role_without_the_dashboard_permission_is_refused_the_dashboard()
    {
        _provider.GetRequiredService<IUserSession>().SignIn(
            new UserSession(1, "none", "No grants", new HashSet<Permission>(), IsAdministrator: false));

        await Should.ThrowAsync<PermissionDeniedException>(() => ReadDashboardAsync());
    }

    [Fact]
    public async Task The_reports_screen_tells_a_cashier_why_it_shows_nothing()
    {
        await SignInAsync("cashier");
        ReportsViewModel screen = _provider.GetRequiredService<ReportsViewModel>();

        await screen.RunAsync(CancellationToken.None);

        screen.Rows.ShouldBeEmpty();
        screen.StatusMessage.ShouldBe("Your role does not allow this action.");
    }

    [Fact]
    public async Task A_cashier_who_counts_the_drawer_is_told_it_was_recorded()
    {
        // Counting the drawer is a cashier's job and reading the shift report is not, so the screen
        // must not answer a successful count with the report's refusal.
        await SignInAsync("cashier");
        ReportsViewModel screen = _provider.GetRequiredService<ReportsViewModel>();
        screen.SelectedKind = screen.Kinds.Single(option => option.Kind == ReportKind.CashierShift);
        await screen.RunAsync(CancellationToken.None);
        // The list of cashiers is drawn from the invoices, and this cashier has sold nothing yet.
        int cashierId = _provider.GetRequiredService<IUserSession>().Current!.UserId;
        screen.SelectedCashier = new SalesCashierOption(cashierId, "cashier");
        screen.DrawerOpeningText = "50";
        screen.DrawerCountedText = "50";

        await screen.RecordDrawerCommand.ExecuteAsync(null);

        screen.StatusMessage.ShouldBe(
            _provider.GetRequiredService<IStrings>()[StringKeys.ReportsDrawerRecorded]);
    }

    [Fact]
    public async Task A_cashier_cannot_export_a_report()
    {
        await SignInAsync("cashier");
        string file = Path.Combine(_root, "report.csv");

        Result result = await ExportAsync(file);

        result.Error.Code.ShouldBe(AuthorizationService.NotAuthorizedCode);
        File.Exists(file).ShouldBeFalse();
    }

    [Fact]
    public async Task A_manager_exports_a_report()
    {
        await SignInAsync("manager");
        string file = Path.Combine(_root, "report.csv");

        Result result = await ExportAsync(file);

        result.IsSuccess.ShouldBeTrue();
        File.Exists(file).ShouldBeTrue();
    }

    private Task<Result> ExportAsync(string file) =>
        _provider.GetRequiredService<ICommandHandler<ExportReportCommand, Result>>().HandleAsync(
            new ExportReportCommand(file, new ExportTable([new ExportColumn("a", "A")], [["1"]])),
            CancellationToken.None);

    private Task<DashboardSnapshot> ReadDashboardAsync() =>
        _provider.GetRequiredService<IDashboardReader>().GetAsync(DateOnly.FromDateTime(DateTime.Now));

    private IEnumerable<(string Name, Func<Task> Read)> EveryReport()
    {
        IReportReader reader = _provider.GetRequiredService<IReportReader>();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var filter = new ReportFilter { From = today, To = today, AsOfDate = today };

        yield return ("daily sales", () => reader.ReadDailySalesAsync(filter));
        yield return ("sales by product", () => reader.ReadSalesByProductAsync(filter));
        yield return ("best sellers", () => reader.ReadBestSellersAsync(filter));
        yield return ("stock on hand", () => reader.ReadStockOnHandAsync(filter));
        yield return ("stock valuation", () => reader.ReadStockValuationAsync(filter));
        yield return ("stock movements", () => reader.ReadStockMovementsAsync(filter));
        yield return ("purchases by supplier", () => reader.ReadPurchasesBySupplierAsync(filter));
        yield return ("profit and loss", () => reader.ReadProfitAndLossAsync(filter));
        yield return ("cashier performance", () => reader.ReadCashierPerformanceAsync(filter));
        yield return ("returns", () => reader.ReadReturnsAsync(filter));
        yield return ("cashier shifts", () => reader.ReadCashierShiftsAsync(filter));
    }

    /// <summary>Creates a user in a seeded role and signs them in with what that role grants.</summary>
    private async Task SignInAsync(string roleCode)
    {
        await using StoreFlowDbContext context = await _provider
            .GetRequiredService<IDbContextFactory<StoreFlowDbContext>>()
            .CreateDbContextAsync();

        Role role = await context.Roles
            .Include(candidate => candidate.RolePermissions)
            .SingleAsync(candidate => candidate.Code == roleCode);

        var user = new User
        {
            Username = roleCode,
            DisplayName = roleCode,
            PasswordHash = "not used",
            RoleId = role.Id,
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        _provider.GetRequiredService<IUserSession>().SignIn(new UserSession(
            user.Id,
            user.Username,
            user.DisplayName,
            role.RolePermissions.Select(grant => grant.Permission).ToHashSet(),
            IsAdministrator: false));
    }
}
