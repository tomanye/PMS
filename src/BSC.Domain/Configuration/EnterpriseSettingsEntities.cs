using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Configuration;

/// <summary>
/// Centralized enterprise settings entity covering all 10 governance & calendar configuration areas:
/// Branding, BSC Cascading Rules, KPI Scoring Thresholds, Ethiopian Calendar & Fiscal Year,
/// Workflow Approvals, Notifications/Escalations, Localization, and Dashboard/Export Defaults.
/// </summary>
public sealed class EnterpriseSystemSettings : AggregateRoot<long>
{
    private EnterpriseSystemSettings() { }

    // 1. Organization & System Preferences
    public string OrganizationNameAm { get; private set; } = "የኢትዮጵያ ድርጅት ሚዛናዊ የውጤት ካርድ";
    public string OrganizationNameEn { get; private set; } = "Enterprise Balanced Scorecard (BSC)";
    public string ThemeKey { get; private set; } = "cobalt-slate";

    // 2. BSC Framework & Cascading Rules
    public bool EnforceSamePerspectiveCascade { get; private set; } = true;
    public bool AllowManyToManyAlignment { get; private set; } = true;
    public int MaxCascadeDepth { get; private set; } = 4;

    // 3. KPI Measurement & Scoring Engine Settings
    public InverseCalculationMode DefaultInverseMode { get; private set; } = InverseCalculationMode.Br033LinearInverse;
    public decimal ExcellentMinPercent { get; private set; } = 95m;
    public decimal GoodMinPercent { get; private set; } = 80m;
    public decimal SatisfactoryMinPercent { get; private set; } = 65m;
    public decimal NeedsImprovementMinPercent { get; private set; } = 50m;
    public decimal MaxClampPercent { get; private set; } = 120m;

    // 4. Planning Period & Ethiopian Calendar Settings
    public CalendarDisplayMode DefaultCalendarMode { get; private set; } = CalendarDisplayMode.DualEthiopianGregorian;
    public int FiscalStartEthMonth { get; private set; } = 11; // Hamle (ሐምሌ)
    public int FiscalStartEthDay { get; private set; } = 1;
    public int FiscalEndEthMonth { get; private set; } = 10; // Sene (ሰኔ)
    public int FiscalEndEthDay { get; private set; } = 30;
    public string ActivePlanYearLabel { get; private set; } = "1/11/2017 – 30/10/2018 ዓ.ም";

    // 5. Workflow & Approval Settings
    public bool RequireMultiLevelPlanApproval { get; private set; } = true;
    public bool RequireEvidenceForKpiApproval { get; private set; } = true;

    // 6. Notifications & Escalations
    public bool EmailAlertsEnabled { get; private set; } = true;
    public bool InAppAlertsEnabled { get; private set; } = true;
    public bool AutoEscalateCriticalKpis { get; private set; } = true;
    public decimal EscalationThresholdPercent { get; private set; } = 65m;

    // 7. Localization & Dashboard/Export Defaults
    public BscLanguage DefaultLanguage { get; private set; } = BscLanguage.Amharic;
    public string NumberFormatLocale { get; private set; } = "en-ET";
    public string DefaultDashboardLens { get; private set; } = "Organizational";
    public ExportFormat DefaultExportFormat { get; private set; } = ExportFormat.Excel;

    public static EnterpriseSystemSettings CreateDefault(string actorId = "SYSTEM") =>
        new() { CreatedBy = actorId };

    public Result Update(
        string organizationNameAm,
        string organizationNameEn,
        string themeKey,
        bool enforceSamePerspectiveCascade,
        bool allowManyToManyAlignment,
        int maxCascadeDepth,
        InverseCalculationMode defaultInverseMode,
        decimal excellentMin,
        decimal goodMin,
        decimal satisfactoryMin,
        decimal needsImprovementMin,
        decimal maxClampPercent,
        CalendarDisplayMode defaultCalendarMode,
        int fiscalStartEthMonth,
        int fiscalStartEthDay,
        int fiscalEndEthMonth,
        int fiscalEndEthDay,
        string activePlanYearLabel,
        bool requireMultiLevelPlanApproval,
        bool requireEvidenceForKpiApproval,
        bool emailAlertsEnabled,
        bool inAppAlertsEnabled,
        bool autoEscalateCriticalKpis,
        decimal escalationThresholdPercent,
        BscLanguage defaultLanguage,
        string numberFormatLocale,
        string defaultDashboardLens,
        ExportFormat defaultExportFormat,
        string actorId)
    {
        if (excellentMin <= goodMin || goodMin <= satisfactoryMin || satisfactoryMin <= needsImprovementMin)
            return Result.Failure("Performance thresholds must descend strictly: Excellent > Good > Satisfactory > Needs Improvement.");
        if (maxCascadeDepth is < 2 or > 8)
            return Result.Failure("Max cascade depth must be between 2 and 8 organizational tiers.");
        if (fiscalStartEthMonth is < 1 or > 13 || fiscalEndEthMonth is < 1 or > 13)
            return Result.Failure("Ethiopian fiscal month must be between 1 (Meskerem) and 13 (Pagume).");

        OrganizationNameAm = organizationNameAm.Trim();
        OrganizationNameEn = organizationNameEn.Trim();
        ThemeKey = string.IsNullOrWhiteSpace(themeKey) ? "cobalt-slate" : themeKey.Trim();
        EnforceSamePerspectiveCascade = enforceSamePerspectiveCascade;
        AllowManyToManyAlignment = allowManyToManyAlignment;
        MaxCascadeDepth = maxCascadeDepth;
        DefaultInverseMode = defaultInverseMode;
        ExcellentMinPercent = excellentMin;
        GoodMinPercent = goodMin;
        SatisfactoryMinPercent = satisfactoryMin;
        NeedsImprovementMinPercent = needsImprovementMin;
        MaxClampPercent = Math.Clamp(maxClampPercent, 100m, 200m);
        DefaultCalendarMode = defaultCalendarMode;
        FiscalStartEthMonth = fiscalStartEthMonth;
        FiscalStartEthDay = Math.Clamp(fiscalStartEthDay, 1, 30);
        FiscalEndEthMonth = fiscalEndEthMonth;
        FiscalEndEthDay = Math.Clamp(fiscalEndEthDay, 1, 30);
        ActivePlanYearLabel = activePlanYearLabel.Trim();
        RequireMultiLevelPlanApproval = requireMultiLevelPlanApproval;
        RequireEvidenceForKpiApproval = requireEvidenceForKpiApproval;
        EmailAlertsEnabled = emailAlertsEnabled;
        InAppAlertsEnabled = inAppAlertsEnabled;
        AutoEscalateCriticalKpis = autoEscalateCriticalKpis;
        EscalationThresholdPercent = escalationThresholdPercent;
        DefaultLanguage = defaultLanguage;
        NumberFormatLocale = string.IsNullOrWhiteSpace(numberFormatLocale) ? "en-ET" : numberFormatLocale.Trim();
        DefaultDashboardLens = string.IsNullOrWhiteSpace(defaultDashboardLens) ? "Organizational" : defaultDashboardLens.Trim();
        DefaultExportFormat = defaultExportFormat;
        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class EthiopianHolidayConfig : AggregateRoot<long>
{
    private EthiopianHolidayConfig() { }

    public string NameAm { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public int EthMonth { get; private set; }
    public int EthDay { get; private set; }
    public bool IsPublicHoliday { get; private set; } = true;
    public string? Notes { get; private set; }

    public static Result<EthiopianHolidayConfig> Create(
        string nameAm, string nameEn, int ethMonth, int ethDay, bool isPublicHoliday, string? notes, string actorId = "SYSTEM")
    {
        if (string.IsNullOrWhiteSpace(nameAm) || string.IsNullOrWhiteSpace(nameEn))
            return Result<EthiopianHolidayConfig>.Failure("Both Amharic and English holiday names are required.");
        if (ethMonth is < 1 or > 13 || ethDay is < 1 or > 30)
            return Result<EthiopianHolidayConfig>.Failure("Invalid Ethiopian month/day.");

        return Result<EthiopianHolidayConfig>.Success(new EthiopianHolidayConfig
        {
            NameAm = nameAm.Trim(),
            NameEn = nameEn.Trim(),
            EthMonth = ethMonth,
            EthDay = ethDay,
            IsPublicHoliday = isPublicHoliday,
            Notes = notes?.Trim(),
            CreatedBy = actorId
        });
    }

    public Result Update(
        string nameAm, string nameEn, int ethMonth, int ethDay, bool isPublicHoliday, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(nameAm) || string.IsNullOrWhiteSpace(nameEn))
            return Result.Failure("Both Amharic and English holiday names are required.");
        if (ethMonth is < 1 or > 13 || ethDay is < 1 or > 30)
            return Result.Failure("Invalid Ethiopian month/day.");
        if (ethMonth == 13 && ethDay > 6)
            return Result.Failure("Pagume (13th month) only has 5 or 6 days.");

        NameAm = nameAm.Trim();
        NameEn = nameEn.Trim();
        EthMonth = ethMonth;
        EthDay = ethDay;
        IsPublicHoliday = isPublicHoliday;
        Notes = notes?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class UserCalendarPreference : Entity<long>
{
    private UserCalendarPreference() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public CalendarDisplayMode PreferredCalendarMode { get; private set; } = CalendarDisplayMode.DualEthiopianGregorian;
    public BscLanguage PreferredLanguage { get; private set; } = BscLanguage.Amharic;
    public DateTime UpdatedAtUtc { get; private set; } = DateTime.UtcNow;

    public static UserCalendarPreference CreateOrUpdate(
        string employeeId, CalendarDisplayMode calendarMode, BscLanguage language) =>
        new()
        {
            EmployeeId = employeeId,
            PreferredCalendarMode = calendarMode,
            PreferredLanguage = language,
            UpdatedAtUtc = DateTime.UtcNow
        };

    public void UpdatePreference(CalendarDisplayMode calendarMode, BscLanguage language)
    {
        PreferredCalendarMode = calendarMode;
        PreferredLanguage = language;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
