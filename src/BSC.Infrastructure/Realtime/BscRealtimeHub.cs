using BSC.Application.Abstractions;
using BSC.Domain.Governance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BSC.Infrastructure.Realtime;

[Authorize]
public sealed class BscRealtimeHub : Hub
{
    public async Task JoinScopeGroup(string scopeChannel) =>
        await Groups.AddToGroupAsync(Context.ConnectionId, scopeChannel);

    public async Task LeaveScopeGroup(string scopeChannel) =>
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, scopeChannel);
}

public sealed class SignalRRealtimePublisher(IHubContext<BscRealtimeHub> hub) : IRealtimeNotificationPublisher
{
    public Task PublishDashboardRefreshAsync(string scopeChannel, object payload, CancellationToken ct = default) =>
        hub.Clients.Groups(scopeChannel, "enterprise").SendAsync("DashboardRefreshRequested", payload, ct);

    public Task PublishEmployeeNotificationAsync(string employeeId, NotificationMessage notification, CancellationToken ct = default) =>
        hub.Clients.User(employeeId).SendAsync("NotificationReceived", notification, ct);
}
