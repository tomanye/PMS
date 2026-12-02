using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Analytics;

public sealed class ReportTemplate : AggregateRoot<long>
{
    private ReportTemplate() { }

    public string Name { get; private set; } = string.Empty;
    public ReportType ReportType { get; private set; }
    public long? FilterOrgUnitId { get; private set; }
    public PerspectiveKind? FilterPerspective { get; private set; }
    public long? FilterObjectiveId { get; private set; }
    public long? FilterKpiId { get; private set; }
    public long? FilterReportingPeriodId { get; private set; }
    public string GroupByField { get; private set; } = "Perspective";
    public string AggregationMode { get; private set; } = "WeightedAverage";
    public string OwnerEmployeeId { get; private set; } = string.Empty;
    public bool IsShared { get; private set; }

    public static Result<ReportTemplate> Create(
        string name,
        ReportType reportType,
        long? orgUnitId,
        PerspectiveKind? perspective,
        long? objectiveId,
        long? kpiId,
        long? periodId,
        string groupByField,
        string aggregationMode,
        string ownerEmployeeId,
        bool isShared)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result<ReportTemplate>.Failure("Report template name is required.");

        return Result<ReportTemplate>.Success(new ReportTemplate
        {
            Name = name.Trim(),
            ReportType = reportType,
            FilterOrgUnitId = orgUnitId,
            FilterPerspective = perspective,
            FilterObjectiveId = objectiveId,
            FilterKpiId = kpiId,
            FilterReportingPeriodId = periodId,
            GroupByField = string.IsNullOrWhiteSpace(groupByField) ? "Perspective" : groupByField.Trim(),
            AggregationMode = string.IsNullOrWhiteSpace(aggregationMode) ? "WeightedAverage" : aggregationMode.Trim(),
            OwnerEmployeeId = ownerEmployeeId,
            IsShared = isShared,
            CreatedBy = ownerEmployeeId
        });
    }
}

public sealed class ScheduledReportSubscription : AggregateRoot<long>
{
    private ScheduledReportSubscription() { }

    public long ReportTemplateId { get; private set; }
    public string CronExpression { get; private set; } = "0 7 * * 1";
    public ExportFormat ExportFormat { get; private set; } = ExportFormat.Pdf;
    public string RecipientEmailsCsv { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; } = true;
    public DateTime? LastRunAtUtc { get; private set; }

    public static Result<ScheduledReportSubscription> Create(long templateId, string cron, ExportFormat format, string recipientsCsv, string actorId)
    {
        if (string.IsNullOrWhiteSpace(recipientsCsv))
            return Result<ScheduledReportSubscription>.Failure("At least one authorized recipient email is required.");

        return Result<ScheduledReportSubscription>.Success(new ScheduledReportSubscription
        {
            ReportTemplateId = templateId,
            CronExpression = string.IsNullOrWhiteSpace(cron) ? "0 7 * * 1" : cron.Trim(),
            ExportFormat = format,
            RecipientEmailsCsv = recipientsCsv.Trim(),
            CreatedBy = actorId
        });
    }

    public void MarkExecuted() => LastRunAtUtc = DateTime.UtcNow;
}
