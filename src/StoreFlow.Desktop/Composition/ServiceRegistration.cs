using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Authorization;
using StoreFlow.Application.Approvals;
using StoreFlow.Application.Backup;
using StoreFlow.Application.Catalog;
using StoreFlow.Application.Common;
using StoreFlow.Application.Identity;
using StoreFlow.Application.Inventory;
using StoreFlow.Application.Reporting;
using StoreFlow.Application.Pos;
using StoreFlow.Application.Scanning;
using StoreFlow.Application.Security;
using StoreFlow.Application.Setup;
using StoreFlow.Application.Theming;
using StoreFlow.Application.Settings;
using StoreFlow.Application.Sales;
using StoreFlow.Application.Updates;
using StoreFlow.Desktop.Localization;
using StoreFlow.Desktop.Printing;
using StoreFlow.Desktop.Services;
using StoreFlow.Desktop.ViewModels;
using StoreFlow.Infrastructure;
using StoreFlow.Infrastructure.Approvals;
using StoreFlow.Infrastructure.Backup;
using StoreFlow.Infrastructure.Catalog;
using StoreFlow.Infrastructure.Export;
using StoreFlow.Infrastructure.Identity;
using StoreFlow.Infrastructure.Inventory;
using StoreFlow.Infrastructure.Persistence;
using StoreFlow.Infrastructure.Pos;
using StoreFlow.Infrastructure.Reporting;
using StoreFlow.Infrastructure.Sales;
using StoreFlow.Infrastructure.Security;
using StoreFlow.Infrastructure.Services;
using StoreFlow.Infrastructure.Settings;
using StoreFlow.Infrastructure.Setup;
using StoreFlow.Infrastructure.Theming;
using StoreFlow.Infrastructure.Updates;

namespace StoreFlow.Desktop.Composition;

/// <summary>
/// Registers every service the application needs. The composition root is the only place that
/// knows which implementation is used for each port.
/// </summary>
public static class ServiceRegistration
{
    /// <summary>The root namespace of the application assembly, used to locate the resource sets.</summary>
    public const string ApplicationName = "StoreFlow.Desktop";

    /// <summary>Adds the application's services to the container.</summary>
    public static IServiceCollection AddStoreFlowServices(
        this IServiceCollection services,
        AppPaths paths,
        ThemeDefinition theme,
        Serilog.ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(theme);

        services.AddSingleton(paths);

        services.AddDbContextFactory<StoreFlowDbContext>((provider, options) =>
        {
            options.UseSqlite($"Data Source={paths.DatabasePath}", sqlite =>
                sqlite.MigrationsAssembly(typeof(StoreFlowDbContext).Assembly.FullName));

            options.AddInterceptors(provider.GetRequiredService<SqlitePragmaInterceptor>());
        });

        services.AddSingleton<SqlitePragmaInterceptor>();
        services.AddSingleton<DatabaseInitializer>();

        // The seam a test uses to fail one write on purpose. The one registered here does
        // nothing, so the running shop behaves exactly as it always has.
        services.AddSingleton<IWriteFaultInjector, NullWriteFaultInjector>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IUserSession, InMemoryUserSession>();
        services.AddSingleton<IAuditWriter, EfAuditWriter>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IScanBuffer, ScanBuffer>();
        services.AddSingleton<IExportService, CsvExportService>();
        services.AddSingleton<IDashboardReader, EfDashboardReader>();

        // The update check. It reaches the public release feed over the internet, which the shop's
        // programme does not need for anything else, so a feed that cannot be reached is simply
        // "no update today".
        services.AddSingleton<IUpdateService>(_ =>
            new GitHubReleaseUpdateService(ApplicationVersion.Current));

        services.AddSingleton<IThemeStore>(_ => new FileThemeStore(paths.ThemesDirectory));
        services.AddSingleton<ITokenVault>(_ => new DpapiTokenVault(paths.TokensDirectory));

        services.AddSingleton<IAuthorizationService, AuthorizationService>();

        services.AddSingleton<ICommandHandler<AuthenticateCommand, Result<UserSession>>, AuthenticateCommandHandler>();
        services.AddSingleton<ICommandHandler<CompleteSetupCommand, Result>, CompleteSetupCommandHandler>();
        services.AddSingleton<IQueryHandler<SetupStatusQuery, Result<SetupStatus>>, SetupStatusQueryHandler>();

        // The catalogue. Authorisation is enforced inside these handlers, so the interface never
        // decides who may do what (PRD §3).
        services.AddSingleton<IProductImageStore, ProductImageStore>();

        services.AddSingleton<ICommandHandler<SaveProductCommand, Result<int>>, SaveProductCommandHandler>();
        services.AddSingleton<ICommandHandler<SetProductActiveCommand, Result>, SetProductActiveCommandHandler>();
        services.AddSingleton<ICommandHandler<SaveCategoryCommand, Result<int>>, SaveCategoryCommandHandler>();
        services.AddSingleton<ICommandHandler<SetCategoryActiveCommand, Result>, SetCategoryActiveCommandHandler>();
        services.AddSingleton<ICommandHandler<SaveUnitCommand, Result<int>>, SaveUnitCommandHandler>();
        services.AddSingleton<ICommandHandler<SetUnitActiveCommand, Result>, SetUnitActiveCommandHandler>();
        services.AddSingleton<ICommandHandler<SaveSupplierCommand, Result<int>>, SaveSupplierCommandHandler>();
        services.AddSingleton<ICommandHandler<SetSupplierActiveCommand, Result>, SetSupplierActiveCommandHandler>();
        services.AddSingleton<ICommandHandler<ImportProductsCommand, Result<ImportSummary>>, ImportProductsCommandHandler>();
        services.AddSingleton<ICommandHandler<ExportProductsCommand, Result<int>>, ExportProductsCommandHandler>();

        services.AddSingleton<IQueryHandler<SearchProductsQuery, Result<ProductPage>>, SearchProductsQueryHandler>();
        services.AddSingleton<IQueryHandler<GetProductQuery, Result<ProductDetails>>, GetProductQueryHandler>();
        services.AddSingleton<IQueryHandler<ListCategoriesQuery, Result<IReadOnlyList<CategorySummary>>>, ListCategoriesQueryHandler>();
        services.AddSingleton<IQueryHandler<ListUnitsQuery, Result<IReadOnlyList<UnitSummary>>>, ListUnitsQueryHandler>();
        services.AddSingleton<IQueryHandler<ListSuppliersQuery, Result<IReadOnlyList<SupplierSummary>>>, ListSuppliersQueryHandler>();
        services.AddSingleton<IQueryHandler<GetCatalogReferenceDataQuery, Result<CatalogReferenceData>>, GetCatalogReferenceDataQueryHandler>();
        services.AddSingleton<IQueryHandler<PreviewProductImportQuery, Result<ProductImportPreview>>, PreviewProductImportQueryHandler>();
        services.AddSingleton<IQueryHandler<ListAuditEntriesQuery, Result<IReadOnlyList<AuditEntryView>>>, ListAuditEntriesQueryHandler>();
        services.AddSingleton<IQueryHandler<GetProductAuditQuery, Result<IReadOnlyList<AuditEntryView>>>, GetProductAuditQueryHandler>();

        // The inventory and purchase screens. Authorisation is enforced inside these handlers, so
        // the interface never decides who may do what (PRD §3).
        services.AddSingleton<ICommandHandler<SavePurchaseCommand, Result<int>>, SavePurchaseCommandHandler>();
        services.AddSingleton<ICommandHandler<PostPurchaseCommand, Result<int>>, PostPurchaseCommandHandler>();
        services.AddSingleton<ICommandHandler<ReversePurchaseCommand, Result<int>>, ReversePurchaseCommandHandler>();
        services.AddSingleton<ICommandHandler<ExportPurchasesCommand, Result<int>>, ExportPurchasesCommandHandler>();
        services.AddSingleton<ICommandHandler<RecordOpeningStockCommand, Result<int>>, RecordOpeningStockCommandHandler>();
        services.AddSingleton<ICommandHandler<PostStockAdjustmentCommand, Result<StockAdjustmentOutcome>>, PostStockAdjustmentCommandHandler>();
        services.AddSingleton<ICommandHandler<SaveStockCountCommand, Result<int>>, SaveStockCountCommandHandler>();
        services.AddSingleton<ICommandHandler<SubmitStockCountCommand, Result>, SubmitStockCountCommandHandler>();
        services.AddSingleton<ICommandHandler<ApproveStockCountCommand, Result>, ApproveStockCountCommandHandler>();
        services.AddSingleton<ICommandHandler<PostStockCountCommand, Result<int>>, PostStockCountCommandHandler>();
        services.AddSingleton<ICommandHandler<CancelStockCountCommand, Result>, CancelStockCountCommandHandler>();

        services.AddSingleton<IQueryHandler<ListPurchasesQuery, Result<IReadOnlyList<PurchaseSummary>>>, ListPurchasesQueryHandler>();
        services.AddSingleton<IQueryHandler<GetPurchaseQuery, Result<PurchaseDetails>>, GetPurchaseQueryHandler>();
        services.AddSingleton<IQueryHandler<ListStockBalancesQuery, Result<IReadOnlyList<StockBalanceSummary>>>, ListStockBalancesQueryHandler>();
        services.AddSingleton<IQueryHandler<ListStockMovementsQuery, Result<IReadOnlyList<StockMovementSummary>>>, ListStockMovementsQueryHandler>();
        services.AddSingleton<IQueryHandler<ListLowStockQuery, Result<IReadOnlyList<LowStockItem>>>, ListLowStockQueryHandler>();
        services.AddSingleton<IQueryHandler<GetInventoryValuationQuery, Result<InventoryValuation>>, GetInventoryValuationQueryHandler>();
        services.AddSingleton<IQueryHandler<ListStockCountsQuery, Result<IReadOnlyList<StockCountSummary>>>, ListStockCountsQueryHandler>();
        services.AddSingleton<IQueryHandler<GetStockCountQuery, Result<StockCountDetails>>, GetStockCountQueryHandler>();
        services.AddSingleton<IQueryHandler<GetInventoryReferenceDataQuery, Result<InventoryReferenceData>>, GetInventoryReferenceDataQueryHandler>();

        // The point of sale. The till posts one sale at a time, and the sale is idempotent: the
        // same checkout key can never make two invoices (PRD POS-07).
        services.AddSingleton<IStoreSettingsReader, StoreSettingsReader>();

        services.AddSingleton<ICommandHandler<PostSaleCommand, Result<SaleReceipt>>, PostSaleCommandHandler>();
        services.AddSingleton<ICommandHandler<HoldCartCommand, Result<HeldCartSummary>>, HoldCartCommandHandler>();
        services.AddSingleton<ICommandHandler<ResumeHeldCartCommand, Result<HeldCartDetails>>, ResumeHeldCartCommandHandler>();
        services.AddSingleton<ICommandHandler<ClearHeldCartCommand, Result>, ClearHeldCartCommandHandler>();

        services.AddSingleton<IQueryHandler<LookupProductByBarcodeQuery, Result<PosProductFacts>>, LookupProductByBarcodeQueryHandler>();
        services.AddSingleton<IQueryHandler<SearchSellableProductsQuery, Result<IReadOnlyList<PosProductFacts>>>, SearchSellableProductsQueryHandler>();
        services.AddSingleton<IQueryHandler<ListHeldCartsQuery, Result<IReadOnlyList<HeldCartSummary>>>, ListHeldCartsQueryHandler>();
        services.AddSingleton<IQueryHandler<GetHeldCartQuery, Result<HeldCartDetails>>, GetHeldCartQueryHandler>();

        // The sales register and the returns. A posted invoice is never edited: it is corrected by
        // a linked return or a linked reversal (PRD §5.7, SAL-06).
        services.AddSingleton<ICommandHandler<PostReturnCommand, Result<RefundReceipt>>, PostReturnCommandHandler>();
        services.AddSingleton<ICommandHandler<ReverseInvoiceCommand, Result<RefundReceipt>>, ReverseInvoiceCommandHandler>();

        services.AddSingleton<IQueryHandler<ListSalesRegisterQuery, Result<IReadOnlyList<SalesRegisterRow>>>, ListSalesRegisterQueryHandler>();
        services.AddSingleton<IQueryHandler<GetSalesInvoiceQuery, Result<SalesInvoiceDetails>>, GetSalesInvoiceQueryHandler>();
        services.AddSingleton<IQueryHandler<GetSalesReturnQuery, Result<SalesReturnDetails>>, GetSalesReturnQueryHandler>();
        services.AddSingleton<IQueryHandler<ListSalesCashiersQuery, Result<IReadOnlyList<SalesCashierOption>>>, ListSalesCashiersQueryHandler>();

        // The reports. Every figure is worked out by the report rules, so the money can be checked
        // by hand against the documents it came from (PRD §5.8).
        // The screens are given the guarded reader. The dashboard is given the reader itself and
        // checks its own permission.
        services.AddSingleton<EfReportReader>();
        services.AddSingleton<IReportReader>(provider => new AuthorizedReportReader(
            provider.GetRequiredService<EfReportReader>(),
            provider.GetRequiredService<IAuthorizationService>()));
        services.AddSingleton<ICommandHandler<ExportReportCommand, Result>, ExportReportCommandHandler>();
        services.AddSingleton<ICommandHandler<RecordDrawerCashCommand, Result>, RecordDrawerCashCommandHandler>();

        // The approvals. A discount over the shop's limit is held for a manager and no invoice is
        // written until the request has been approved (PRD §3, UAT-13).
        services.AddSingleton<ICommandHandler<RequestDiscountApprovalCommand, Result<ApprovalRequestSummary>>, RequestDiscountApprovalCommandHandler>();
        services.AddSingleton<ICommandHandler<DecideApprovalRequestCommand, Result<ApprovalRequestSummary>>, DecideApprovalRequestCommandHandler>();
        services.AddSingleton<IQueryHandler<ListApprovalRequestsQuery, Result<IReadOnlyList<ApprovalRequestSummary>>>, ListApprovalRequestsQueryHandler>();
        services.AddSingleton<IQueryHandler<GetApprovalRequestQuery, Result<ApprovalRequestSummary>>, GetApprovalRequestQueryHandler>();

        // The backup screen, the restore wizard and the recovery wizard. The backup engine works
        // against the port, so a new destination is one more implementation and nothing else
        // changes here.
        services.AddSingleton<BackupSettingsStore>();
        services.AddSingleton<IBackupScheduleSettingsStore>(provider => provider.GetRequiredService<BackupSettingsStore>());
        services.AddSingleton<IStoreSettingsWriter>(provider => provider.GetRequiredService<BackupSettingsStore>());
        services.AddSingleton<ICloudBackupConfigurationProvider, CloudBackupConfigurationProvider>();
        services.AddSingleton<IBackupTargetFactory, BackupTargetFactory>();
        services.AddSingleton<IBackupCaptureService, SqliteBackupCaptureService>();
        services.AddSingleton<IBackupRestoreService, BackupRestoreService>();
        services.AddSingleton<BackupRunner>();
        services.AddSingleton<IMigrationBackupHook, MigrationBackupHook>();
        services.AddSingleton<ISaleActivityMonitor, SaleActivityMonitor>();

        services.AddSingleton<ICommandHandler<CreateBackupCommand, Result<BackupRunResult>>, CreateBackupCommandHandler>();
        services.AddSingleton<IQueryHandler<ListBackupTargetsQuery, Result<IReadOnlyList<BackupTargetSummary>>>, ListBackupTargetsQueryHandler>();
        services.AddSingleton<IQueryHandler<TestBackupTargetQuery, Result<BackupTargetTestResult>>, TestBackupTargetQueryHandler>();
        services.AddSingleton<IQueryHandler<ListBackupHistoryQuery, Result<IReadOnlyList<BackupHistoryEntry>>>, ListBackupHistoryQueryHandler>();
        services.AddSingleton<IQueryHandler<ListBackupArtifactsQuery, Result<IReadOnlyList<BackupArtifactInfo>>>, ListBackupArtifactsQueryHandler>();
        services.AddSingleton<IQueryHandler<InspectBackupQuery, Result<RestorePreview>>, InspectBackupQueryHandler>();
        services.AddSingleton<ICommandHandler<RestoreBackupCommand, Result<RestoreOutcome>>, RestoreBackupCommandHandler>();
        services.AddSingleton<ICommandHandler<RecoverStoreCommand, Result<RestoreOutcome>>, RecoverStoreCommandHandler>();
        services.AddSingleton<IQueryHandler<GetBackupScheduleQuery, Result<BackupScheduleView>>, GetBackupScheduleQueryHandler>();
        services.AddSingleton<ICommandHandler<SaveBackupScheduleCommand, Result>, SaveBackupScheduleCommandHandler>();
        services.AddSingleton<ICommandHandler<RunScheduledBackupsCommand, Result<int>>, RunScheduledBackupsCommandHandler>();

        services.AddSingleton<IBackupDialogs, BackupDialogs>();
        services.AddTransient<BackupViewModel>();
        services.AddTransient<RestoreWizardViewModel>();
        services.AddTransient<RecoveryWizardViewModel>();

        services.AddLogging(logging =>
        {
            logging.ClearProviders();

            if (logger is not null)
            {
                logging.AddSerilog(logger, dispose: false);
            }
        });

        services.AddLocalization(options => options.ResourcesPath = "Resources");

        services.AddSingleton<IStrings, Strings>();
        services.AddSingleton<LanguageService>();

        services.AddSingleton<IThemeService>(provider =>
            new WpfThemeService(
                System.Windows.Application.Current.Resources,
                theme,
                provider.GetRequiredService<LanguageService>()));

        services.AddTransient<ShellViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<FirstRunViewModel>();

        // The catalogue's screens. Each one is built fresh when the owner opens it, so it always
        // shows what the database holds at that moment.
        services.AddSingleton<ICatalogDialogs, CatalogDialogs>();
        services.AddTransient<ProductsViewModel>();
        services.AddTransient<CategoriesViewModel>();
        services.AddTransient<UnitsViewModel>();
        services.AddTransient<SuppliersViewModel>();
        services.AddTransient<AuditViewModel>();
        services.AddTransient<ProductEditorViewModel>();
        services.AddTransient<CsvImportViewModel>();

        // The purchase and inventory screens, and the dialogs they open.
        services.AddSingleton<IInventoryDialogs, InventoryDialogs>();
        services.AddTransient<PurchasesViewModel>();
        services.AddTransient<InventoryViewModel>();
        services.AddTransient<PurchaseEditorViewModel>();
        services.AddTransient<StockAdjustmentViewModel>();
        services.AddTransient<OpeningStockViewModel>();
        services.AddTransient<StockCountViewModel>();

        // The till, its dialogs and the printer behind them. The receipt is drawn from the same
        // layout the printer uses, so the preview is the paper and not a picture of it.
        services.AddSingleton<IPosDialogs, PosDialogs>();
        services.AddSingleton<IPrintService, WindowsPrintService>();
        services.AddSingleton<ReceiptBuilder>();
        services.AddTransient<PosViewModel>();

        // The sales register, its dialogs and the two view models behind them.
        services.AddSingleton<ISalesDialogs, SalesDialogs>();
        services.AddTransient<SalesViewModel>();
        services.AddTransient<ReturnDialogViewModel>();
        services.AddTransient<ReverseDialogViewModel>();

        // The reports screen and the approvals screen.
        services.AddTransient<ReportsViewModel>();
        services.AddTransient<ApprovalsViewModel>();

        // The users and roles screen.
        services.AddSingleton<IQueryHandler<ListUsersQuery, Result<IReadOnlyList<UserSummary>>>, ListUsersQueryHandler>();
        services.AddSingleton<IQueryHandler<ListRolesQuery, Result<IReadOnlyList<RoleSummary>>>, ListRolesQueryHandler>();
        services.AddSingleton<ICommandHandler<CreateUserCommand, Result<UserSummary>>, CreateUserCommandHandler>();
        services.AddSingleton<ICommandHandler<ChangeUserRoleCommand, Result<UserSummary>>, ChangeUserRoleCommandHandler>();
        services.AddSingleton<ICommandHandler<SetUserActiveCommand, Result<UserSummary>>, SetUserActiveCommandHandler>();
        services.AddTransient<UsersViewModel>();

        return services;
    }
}
