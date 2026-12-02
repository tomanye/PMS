using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.ContinuousReview;

public enum EpdmsCadence { Monthly = 1, Quarterly = 2 }

public sealed record LowEpdmsCheckInDomainEvent(long EpdmsRecordId, string EmployeeId, decimal AchievementPercent) : DomainEventBase;

/// <summary>
/// Migrated from PMS.Modules.ContinuousReview.Domain.EpdmsRecord
/// Preserves monthly/quarterly check-ins, <80% low-performance detection, and employee sign-off.
/// </summary>
public sealed class EpdmsRecord : AggregateRoot<long>
{
    private EpdmsRecord() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public long OrgUnitId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public EpdmsCadence Cadence { get; private set; }
    public int CalendarYear { get; private set; }
    public int CalendarMonth { get; private set; }
    public int FiscalQuarter { get; private set; }
    public string DeliverableTitle { get; private set; } = string.Empty;
    public decimal PlannedValue { get; private set; }
    public decimal ActualValue { get; private set; }
    public decimal AchievementPercent { get; private set; }
    public bool IsLowPerformed => AchievementPercent < 80.00m;
    public string CoachingNotes { get; private set; } = string.Empty;
    public string ReviewerEmployeeId { get; private set; } = string.Empty;
    public bool SignedByEmployee { get; private set; }
    public DateTime? SignedByEmployeeAtUtc { get; private set; }

    public static Result<EpdmsRecord> Create(
        string rawEmployeeId,
        long orgUnitId,
        string costCenter,
        EpdmsCadence cadence,
        int calendarYear,
        int calendarMonth,
        string deliverableTitle,
        decimal plannedValue,
        decimal actualValue,
        string coachingNotes,
        string reviewerRawId)
    {
        var emp = Shared.EmployeeId.Create(rawEmployeeId);
        if (emp.IsFailure) return Result<EpdmsRecord>.Failure(emp.Error!);

        var rev = Shared.EmployeeId.Create(reviewerRawId);
        if (rev.IsFailure) return Result<EpdmsRecord>.Failure(rev.Error!);

        if (calendarMonth is < 1 or > 12)
            return Result<EpdmsRecord>.Failure("Calendar month must be between 1 and 12.");

        if (string.IsNullOrWhiteSpace(deliverableTitle))
            return Result<EpdmsRecord>.Failure("Deliverable title is required.");

        var ach = plannedValue <= 0m ? (actualValue > 0m ? 100.00m : 0.00m) : Math.Round(Math.Clamp((actualValue / plannedValue) * 100.00m, 0m, 150m), 2);
        var fiscalQuarter = ((calendarMonth + 5) % 12) / 3 + 1; // BR-017 July-start fiscal quarters

        var record = new EpdmsRecord
        {
            EmployeeId = emp.Value.Value,
            OrgUnitId = orgUnitId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            Cadence = cadence,
            CalendarYear = calendarYear,
            CalendarMonth = calendarMonth,
            FiscalQuarter = fiscalQuarter,
            DeliverableTitle = deliverableTitle.Trim(),
            PlannedValue = plannedValue,
            ActualValue = actualValue,
            AchievementPercent = ach,
            CoachingNotes = coachingNotes?.Trim() ?? string.Empty,
            ReviewerEmployeeId = rev.Value.Value
        };

        if (record.IsLowPerformed)
            record.RaiseDomainEvent(new LowEpdmsCheckInDomainEvent(record.Id, record.EmployeeId, record.AchievementPercent));

        return Result<EpdmsRecord>.Success(record);
    }

    public Result SignByEmployee(string actorEmployeeId)
    {
        if (actorEmployeeId != EmployeeId)
            return Result.Failure("Only the evaluated employee can sign their EPDMS check-in.");

        if (SignedByEmployee)
            return Result.Failure("EPDMS check-in has already been signed.");

        SignedByEmployee = true;
        SignedByEmployeeAtUtc = DateTime.UtcNow;
        TouchRevision(actorEmployeeId);
        return Result.Success();
    }
}
