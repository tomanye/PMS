using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Configuration;

/// <summary>
/// Migrated from PMS.Modules.Configuration.Domain.ConfigurationEntities:
/// PerformanceRatingScale, OperationalWindowGate, StandardObjectiveCatalog,
/// StandardKpiCatalog, MeasurementUnitCatalog, CurrencyCatalog.
/// </summary>
public sealed class StandardObjectiveCatalog : AggregateRoot<long>
{
    private StandardObjectiveCatalog() { }
    public string Perspective { get; private set; } = string.Empty;
    public string StrategicTheme { get; private set; } = string.Empty;
    public string ObjectiveName { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    public static StandardObjectiveCatalog Create(string perspective, string theme, string name, string? description) =>
        new()
        {
            Perspective = perspective.Trim(),
            StrategicTheme = theme.Trim(),
            ObjectiveName = name.Trim(),
            Description = description?.Trim()
        };

    public Result Update(string perspective, string theme, string name, string? description, string actorId)
    {
        if (string.IsNullOrWhiteSpace(perspective) || string.IsNullOrWhiteSpace(theme) || string.IsNullOrWhiteSpace(name))
            return Result.Failure("Perspective, strategic theme, and objective name are required.");

        Perspective = perspective.Trim();
        StrategicTheme = theme.Trim();
        ObjectiveName = name.Trim();
        Description = description?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }
}

public sealed class StandardKpiCatalog : AggregateRoot<long>
{
    private StandardKpiCatalog() { }
    public string Perspective { get; private set; } = string.Empty;
    public string KpiName { get; private set; } = string.Empty;
    public string Formula { get; private set; } = string.Empty;
    public string Unit { get; private set; } = "%";
    public string Frequency { get; private set; } = "Quarterly";
    public string Direction { get; private set; } = "HigherIsBetter";
    public string? Description { get; private set; }

    public static StandardKpiCatalog Create(string perspective, string name, string formula, string unit, string frequency, string direction, string? description) =>
        new()
        {
            Perspective = perspective.Trim(),
            KpiName = name.Trim(),
            Formula = formula.Trim(),
            Unit = unit.Trim(),
            Frequency = frequency.Trim(),
            Direction = direction.Trim(),
            Description = description?.Trim()
        };

    public Result Update(string perspective, string name, string formula, string unit, string frequency, string direction, string? description, string actorId)
    {
        if (string.IsNullOrWhiteSpace(perspective) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(formula))
            return Result.Failure("Perspective, KPI name, and formula are required.");

        Perspective = perspective.Trim();
        KpiName = name.Trim();
        Formula = formula.Trim();
        Unit = string.IsNullOrWhiteSpace(unit) ? "%" : unit.Trim();
        Frequency = string.IsNullOrWhiteSpace(frequency) ? "Quarterly" : frequency.Trim();
        Direction = string.IsNullOrWhiteSpace(direction) ? "HigherIsBetter" : direction.Trim();
        Description = description?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }
}

public sealed class MeasurementUnitCatalog : Entity<long>
{
    public string Code { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class CurrencyCatalog : Entity<long>
{
    public string IsoCode { get; set; } = "ETB";
    public string Symbol { get; set; } = "Br";
    public string Name { get; set; } = "Ethiopian Birr";
}
