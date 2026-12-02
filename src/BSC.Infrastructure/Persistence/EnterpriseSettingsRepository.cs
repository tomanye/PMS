using BSC.Application.Configuration;
using BSC.Domain.Configuration;
using BSC.Domain.Governance;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class EnterpriseSettingsRepository(BscDbContext db) : IEnterpriseSettingsRepository
{
    public async Task<EnterpriseSystemSettings> GetOrCreateSettingsAsync(CancellationToken ct = default)
    {
        var existing = await db.EnterpriseSystemSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (existing is not null)
            return existing;

        var created = EnterpriseSystemSettings.CreateDefault();
        await db.EnterpriseSystemSettings.AddAsync(created, ct);
        await db.SaveChangesAsync(ct);
        return created;
    }

    public async Task<IReadOnlyList<EthiopianHolidayConfig>> ListHolidaysAsync(CancellationToken ct = default) =>
        await db.EthiopianHolidays.AsNoTracking()
            .Where(h => h.Status == RecordStatus.Active)
            .OrderBy(h => h.EthMonth)
            .ThenBy(h => h.EthDay)
            .ToListAsync(ct);

    public Task<EthiopianHolidayConfig?> FindHolidayAsync(long id, CancellationToken ct = default) =>
        db.EthiopianHolidays.FirstOrDefaultAsync(h => h.Id == id, ct);

    public async Task AddHolidayAsync(EthiopianHolidayConfig holiday, CancellationToken ct = default) =>
        await db.EthiopianHolidays.AddAsync(holiday, ct);

    public async Task RemoveHolidayAsync(long id, CancellationToken ct = default)
    {
        var item = await db.EthiopianHolidays.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (item is not null)
            db.EthiopianHolidays.Remove(item);
    }

    public Task<UserCalendarPreference?> FindUserPreferenceAsync(string employeeId, CancellationToken ct = default) =>
        db.UserCalendarPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.EmployeeId == employeeId, ct);

    public async Task UpsertUserPreferenceAsync(string employeeId, CalendarDisplayMode mode, BscLanguage lang, CancellationToken ct = default)
    {
        var existing = await db.UserCalendarPreferences.FirstOrDefaultAsync(p => p.EmployeeId == employeeId, ct);
        if (existing is null)
            await db.UserCalendarPreferences.AddAsync(UserCalendarPreference.CreateOrUpdate(employeeId, mode, lang), ct);
        else
            existing.UpdatePreference(mode, lang);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> ListRecentAuditLogsAsync(int take = 50, CancellationToken ct = default) =>
        await db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WindowGate>> ListWindowGatesAsync(CancellationToken ct = default) =>
        await db.WindowGates.AsNoTracking()
            .OrderByDescending(w => w.OpensAtUtc)
            .ToListAsync(ct);
}
