using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Authorization;
using StoreFlow.Application.Common;
using StoreFlow.Application.Reporting;
using StoreFlow.Domain.Authorization;

namespace StoreFlow.Infrastructure.Reporting;

/// <summary>
/// Writes a report to a file, for whoever holds <see cref="Permission.ReportExport"/>.
/// </summary>
public sealed class ExportReportCommandHandler(
    IAuthorizationService authorization,
    IExportService exportService) : ICommandHandler<ExportReportCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> HandleAsync(ExportReportCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result permitted = await authorization.RequireAsync(Permission.ReportExport, cancellationToken);

        return permitted.IsFailure
            ? permitted
            : await exportService.WriteCsvAsync(command.FilePath, command.Table, cancellationToken);
    }
}
