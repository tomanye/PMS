using BSC.Application.Abstractions;
using BSC.Application.Common;
using BSC.Domain.Configuration;
using BSC.Domain.Governance;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Configuration;

public interface IEnterpriseSettingsRepository
{
    Task<EnterpriseSystemSettings> GetOrCreateSettingsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EthiopianHolidayConfig>> ListHolidaysAsync(CancellationToken ct = default);
    Task<EthiopianHolidayConfig?> FindHolidayAsync(long id, CancellationToken ct = default);
    Task AddHolidayAsync(EthiopianHolidayConfig holiday, CancellationToken ct = default);
    Task RemoveHolidayAsync(long id, CancellationToken ct = default);
    Task<UserCalendarPreference?> FindUserPreferenceAsync(string employeeId, CancellationToken ct = default);
    Task UpsertUserPreferenceAsync(string employeeId, CalendarDisplayMode mode, BscLanguage lang, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogEntry>> ListRecentAuditLogsAsync(int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<WindowGate>> ListWindowGatesAsync(CancellationToken ct = default);
}

public sealed record EnterpriseSettingsDto(
    string OrganizationNameAm,
    string OrganizationNameEn,
    string ThemeKey,
    bool EnforceSamePerspectiveCascade,
    bool AllowManyToManyAlignment,
    int MaxCascadeDepth,
    InverseCalculationMode DefaultInverseMode,
    decimal ExcellentMinPercent,
    decimal GoodMinPercent,
    decimal SatisfactoryMinPercent,
    decimal NeedsImprovementMinPercent,
    decimal MaxClampPercent,
    CalendarDisplayMode DefaultCalendarMode,
    int FiscalStartEthMonth,
    int FiscalStartEthDay,
    int FiscalEndEthMonth,
    int FiscalEndEthDay,
    string ActivePlanYearLabel,
    bool RequireMultiLevelPlanApproval,
    bool RequireEvidenceForKpiApproval,
    bool EmailAlertsEnabled,
    bool InAppAlertsEnabled,
    bool AutoEscalateCriticalKpis,
    decimal EscalationThresholdPercent,
    BscLanguage DefaultLanguage,
    string NumberFormatLocale,
    string DefaultDashboardLens,
    ExportFormat DefaultExportFormat);

public sealed record GetEnterpriseSettingsQuery : IQuery<EnterpriseSettingsDto>;

public sealed class GetEnterpriseSettingsHandler(IEnterpriseSettingsRepository repo)
    : IRequestHandler<GetEnterpriseSettingsQuery, EnterpriseSettingsDto>
{
    public async Task<EnterpriseSettingsDto> Handle(GetEnterpriseSettingsQuery request, CancellationToken ct)
    {
        var s = await repo.GetOrCreateSettingsAsync(ct);
        return new EnterpriseSettingsDto(
            s.OrganizationNameAm, s.OrganizationNameEn, s.ThemeKey,
            s.EnforceSamePerspectiveCascade, s.AllowManyToManyAlignment, s.MaxCascadeDepth,
            s.DefaultInverseMode, s.ExcellentMinPercent, s.GoodMinPercent, s.SatisfactoryMinPercent, s.NeedsImprovementMinPercent, s.MaxClampPercent,
            s.DefaultCalendarMode, s.FiscalStartEthMonth, s.FiscalStartEthDay, s.FiscalEndEthMonth, s.FiscalEndEthDay, s.ActivePlanYearLabel,
            s.RequireMultiLevelPlanApproval, s.RequireEvidenceForKpiApproval,
            s.EmailAlertsEnabled, s.InAppAlertsEnabled, s.AutoEscalateCriticalKpis, s.EscalationThresholdPercent,
            s.DefaultLanguage, s.NumberFormatLocale, s.DefaultDashboardLens, s.DefaultExportFormat);
    }
}

public sealed record UpdateEnterpriseSettingsCommand(
    string OrganizationNameAm,
    string OrganizationNameEn,
    string ThemeKey,
    bool EnforceSamePerspectiveCascade,
    bool AllowManyToManyAlignment,
    int MaxCascadeDepth,
    InverseCalculationMode DefaultInverseMode,
    decimal ExcellentMinPercent,
    decimal GoodMinPercent,
    decimal SatisfactoryMinPercent,
    decimal NeedsImprovementMinPercent,
    decimal MaxClampPercent,
    CalendarDisplayMode DefaultCalendarMode,
    int FiscalStartEthMonth,
    int FiscalStartEthDay,
    int FiscalEndEthMonth,
    int FiscalEndEthDay,
    string ActivePlanYearLabel,
    bool RequireMultiLevelPlanApproval,
    bool RequireEvidenceForKpiApproval,
    bool EmailAlertsEnabled,
    bool InAppAlertsEnabled,
    bool AutoEscalateCriticalKpis,
    decimal EscalationThresholdPercent,
    BscLanguage DefaultLanguage,
    string NumberFormatLocale,
    string DefaultDashboardLens,
    ExportFormat DefaultExportFormat) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.SettingsManageSettings;
}

public sealed class UpdateEnterpriseSettingsValidator : AbstractValidator<UpdateEnterpriseSettingsCommand>
{
    public UpdateEnterpriseSettingsValidator()
    {
        RuleFor(x => x.OrganizationNameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.OrganizationNameAm).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MaxCascadeDepth).InclusiveBetween(2, 8);
        RuleFor(x => x.FiscalStartEthMonth).InclusiveBetween(1, 13);
        RuleFor(x => x.FiscalEndEthMonth).InclusiveBetween(1, 13);
    }
}

public sealed class UpdateEnterpriseSettingsHandler(
    IEnterpriseSettingsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpdateEnterpriseSettingsCommand, Result>
{
    public async Task<Result> Handle(UpdateEnterpriseSettingsCommand req, CancellationToken ct)
    {
        var s = await repo.GetOrCreateSettingsAsync(ct);
        var res = s.Update(
            req.OrganizationNameAm, req.OrganizationNameEn, req.ThemeKey,
            req.EnforceSamePerspectiveCascade, req.AllowManyToManyAlignment, req.MaxCascadeDepth,
            req.DefaultInverseMode, req.ExcellentMinPercent, req.GoodMinPercent, req.SatisfactoryMinPercent, req.NeedsImprovementMinPercent, req.MaxClampPercent,
            req.DefaultCalendarMode, req.FiscalStartEthMonth, req.FiscalStartEthDay, req.FiscalEndEthMonth, req.FiscalEndEthDay, req.ActivePlanYearLabel,
            req.RequireMultiLevelPlanApproval, req.RequireEvidenceForKpiApproval,
            req.EmailAlertsEnabled, req.InAppAlertsEnabled, req.AutoEscalateCriticalKpis, req.EscalationThresholdPercent,
            req.DefaultLanguage, req.NumberFormatLocale, req.DefaultDashboardLens, req.DefaultExportFormat,
            currentUser.EmployeeId.Value);

        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record AddEthiopianHolidayCommand(
    string NameAm, string NameEn, int EthMonth, int EthDay, bool IsPublicHoliday, string? Notes) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.SettingsManageSettings;
}

public sealed class AddEthiopianHolidayHandler(
    IEnterpriseSettingsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<AddEthiopianHolidayCommand, Result<long>>
{
    public async Task<Result<long>> Handle(AddEthiopianHolidayCommand req, CancellationToken ct)
    {
        var res = EthiopianHolidayConfig.Create(
            req.NameAm, req.NameEn, req.EthMonth, req.EthDay, req.IsPublicHoliday, req.Notes, currentUser.EmployeeId.Value);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddHolidayAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

public sealed record UpdateEthiopianHolidayCommand(
    long HolidayId, string NameAm, string NameEn, int EthMonth, int EthDay, bool IsPublicHoliday, string? Notes) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.SettingsManageSettings;
}

public sealed class UpdateEthiopianHolidayValidator : AbstractValidator<UpdateEthiopianHolidayCommand>
{
    public UpdateEthiopianHolidayValidator()
    {
        RuleFor(x => x.HolidayId).GreaterThan(0);
        RuleFor(x => x.NameAm).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EthMonth).InclusiveBetween(1, 13);
        RuleFor(x => x.EthDay).InclusiveBetween(1, 30);
    }
}

public sealed class UpdateEthiopianHolidayHandler(
    IEnterpriseSettingsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<UpdateEthiopianHolidayCommand, Result>
{
    public async Task<Result> Handle(UpdateEthiopianHolidayCommand req, CancellationToken ct)
    {
        var item = await repo.FindHolidayAsync(req.HolidayId, ct);
        if (item is null) return Result.Failure("Ethiopian holiday record not found.");
        var res = item.Update(req.NameAm, req.NameEn, req.EthMonth, req.EthDay, req.IsPublicHoliday, req.Notes, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record DeleteEthiopianHolidayCommand(long HolidayId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.SettingsManageSettings;
}

public sealed class DeleteEthiopianHolidayHandler(
    IEnterpriseSettingsRepository repo,
    IUnitOfWork uow) : IRequestHandler<DeleteEthiopianHolidayCommand, Result>
{
    public async Task<Result> Handle(DeleteEthiopianHolidayCommand req, CancellationToken ct)
    {
        await repo.RemoveHolidayAsync(req.HolidayId, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record GetEthiopianHolidaysQuery : IQuery<IReadOnlyList<EthiopianHolidayConfig>>;
public sealed record GetRecentAuditLogsQuery(int Take = 50) : IQuery<IReadOnlyList<AuditLogEntry>>;
public sealed record GetWindowGatesQuery : IQuery<IReadOnlyList<WindowGate>>;

public sealed class EnterpriseSettingsReadHandlers(IEnterpriseSettingsRepository repo) :
    IRequestHandler<GetEthiopianHolidaysQuery, IReadOnlyList<EthiopianHolidayConfig>>,
    IRequestHandler<GetRecentAuditLogsQuery, IReadOnlyList<AuditLogEntry>>,
    IRequestHandler<GetWindowGatesQuery, IReadOnlyList<WindowGate>>
{
    public Task<IReadOnlyList<EthiopianHolidayConfig>> Handle(GetEthiopianHolidaysQuery req, CancellationToken ct) =>
        repo.ListHolidaysAsync(ct);

    public Task<IReadOnlyList<AuditLogEntry>> Handle(GetRecentAuditLogsQuery req, CancellationToken ct) =>
        repo.ListRecentAuditLogsAsync(req.Take, ct);

    public Task<IReadOnlyList<WindowGate>> Handle(GetWindowGatesQuery req, CancellationToken ct) =>
        repo.ListWindowGatesAsync(ct);
}

public sealed record SaveUserCalendarPreferenceCommand(
    CalendarDisplayMode CalendarMode, BscLanguage Language) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.DashboardView;
}

public sealed class SaveUserCalendarPreferenceHandler(
    IEnterpriseSettingsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<SaveUserCalendarPreferenceCommand, Result>
{
    public async Task<Result> Handle(SaveUserCalendarPreferenceCommand req, CancellationToken ct)
    {
        await repo.UpsertUserPreferenceAsync(currentUser.EmployeeId.Value, req.CalendarMode, req.Language, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
