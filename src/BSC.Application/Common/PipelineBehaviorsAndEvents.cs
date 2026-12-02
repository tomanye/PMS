using BSC.Application.Abstractions;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Common;

public sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any()) return await next();

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken)));
        var failures = results.SelectMany(r => r.Errors).Where(f => f is not null).ToList();

        if (failures.Count != 0)
            throw new ValidationException(failures);

        return await next();
    }
}

public sealed class ForbiddenAccessException(string message, string? requiredPermission = null)
    : Exception(message)
{
    public string? RequiredPermission { get; } = requiredPermission;
}

public sealed class AuthorizationBehavior<TRequest, TResponse>(
    ICurrentUserContext currentUser) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is IRequirePermission single)
        {
            if (!currentUser.IsAuthenticated)
                throw new UnauthorizedAccessException("Authentication is required to perform this action.");
            if (!currentUser.HasPermission(single.RequiredPermission))
                throw new ForbiddenAccessException($"Missing required permission '{single.RequiredPermission}'.", single.RequiredPermission);
        }
        else if (request is IRequireAnyPermission multi)
        {
            if (!currentUser.IsAuthenticated)
                throw new UnauthorizedAccessException("Authentication is required to perform this action.");
            if (!currentUser.HasAnyPermission([.. multi.RequiredPermissions]))
                throw new ForbiddenAccessException(
                    $"Missing required permissions ({string.Join(", ", multi.RequiredPermissions)}).",
                    string.Join(",", multi.RequiredPermissions));
        }

        return await next();
    }
}

public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger,
    ICurrentUserContext currentUser) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "ANON";
        logger.LogInformation("Executing {RequestName} by Actor {Actor}", typeof(TRequest).Name, actor);
        return await next();
    }
}

public sealed record LowPerformerEvaluatedIntegrationEvent(
    long EvaluationId,
    string EmployeeId,
    long OrgUnitId,
    string CostCenter,
    decimal FinalScoreOutOf5,
    string SupervisorId) : INotification;
