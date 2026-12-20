using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Common;

namespace StoreFlow.Application.Reporting;

/// <summary>Writes the report that is on screen to a CSV file.</summary>
/// <param name="FilePath">Where to write the file.</param>
/// <param name="Table">The columns and rows of the report.</param>
public sealed record ExportReportCommand(string FilePath, ExportTable Table) : ICommand<Result>;
