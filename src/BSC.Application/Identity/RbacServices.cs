using BSC.Application.Abstractions;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Identity;

public sealed record RbacRoleDto(
    string Id,
    string Name,
    string Description,
    bool IsSystemRole,
    int AssignedUserCount,
    IReadOnlyList<string> Permissions);

public sealed record RbacUserDto(
    string UserId,
    string UserName,
    string EmployeeId,
    string FullName,
    string Email,
    long? OrgUnitId,
    string OrgUnitName,
    string CostCenter,
    bool IsLockedOut,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> DirectPermissions,
    IReadOnlyList<string> EffectivePermissions,
    string DashboardPersona);

public sealed record RbacWorkspaceDto(
    IReadOnlyList<BscPermissionDescriptor> PermissionCatalog,
    IReadOnlyList<RbacRoleDto> Roles,
    IReadOnlyList<RbacUserDto> Users);

public interface IRbacManagementService
{
    Task<RbacWorkspaceDto> GetWorkspaceAsync(CancellationToken ct = default);
    Task<Result<string>> CreateRoleAsync(string name, string description, IReadOnlyList<string> permissions, CancellationToken ct = default);
    Task<Result> UpdateRoleAsync(string roleId, string name, string description, IReadOnlyList<string> permissions, CancellationToken ct = default);
    Task<Result> DeleteRoleAsync(string roleId, CancellationToken ct = default);
    Task<Result> SaveRolePermissionsAsync(string roleId, IReadOnlyList<string> permissions, CancellationToken ct = default);
    Task<Result> SaveUserAccessAsync(string userId, IReadOnlyList<string> roles, IReadOnlyList<string> directPermissions, long? orgUnitId, string? costCenter, bool isLockedOut, CancellationToken ct = default);
    Task<Result> ResetUserPasswordAsync(string userId, string newPassword, CancellationToken ct = default);
}

public sealed record GetRbacWorkspaceQuery : IQuery<RbacWorkspaceDto>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacRead;
}

public sealed record CreateRoleCommand(
    string Name,
    string Description,
    IReadOnlyList<string> Permissions) : ICommand<string>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacCreate;
}

public sealed record UpdateRoleCommand(
    string RoleId,
    string Name,
    string Description,
    IReadOnlyList<string> Permissions) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacUpdate;
}

public sealed record DeleteRoleCommand(string RoleId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacDelete;
}

public sealed record SaveRolePermissionsCommand(
    string RoleId,
    IReadOnlyList<string> Permissions) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacUpdate;
}

public sealed record SaveUserAccessCommand(
    string UserId,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> DirectPermissions,
    long? OrgUnitId,
    string? CostCenter,
    bool IsLockedOut) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacUpdate;
}

public sealed record ResetUserPasswordCommand(
    string UserId,
    string NewPassword) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.RbacManageSettings;
}

public sealed class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class SaveUserAccessValidator : AbstractValidator<SaveUserAccessCommand>
{
    public SaveUserAccessValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Roles).NotEmpty().WithMessage("At least one role must be assigned to the user.");
    }
}

public sealed class ResetUserPasswordValidator : AbstractValidator<ResetUserPasswordCommand>
{
    public ResetUserPasswordValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(10)
            .WithMessage("Password must be at least 10 characters long and meet complexity rules.");
    }
}

public sealed class RbacHandlers(IRbacManagementService rbac) :
    IRequestHandler<GetRbacWorkspaceQuery, RbacWorkspaceDto>,
    IRequestHandler<CreateRoleCommand, Result<string>>,
    IRequestHandler<UpdateRoleCommand, Result>,
    IRequestHandler<DeleteRoleCommand, Result>,
    IRequestHandler<SaveRolePermissionsCommand, Result>,
    IRequestHandler<SaveUserAccessCommand, Result>,
    IRequestHandler<ResetUserPasswordCommand, Result>
{
    public Task<RbacWorkspaceDto> Handle(GetRbacWorkspaceQuery request, CancellationToken ct) =>
        rbac.GetWorkspaceAsync(ct);

    public Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct) =>
        rbac.CreateRoleAsync(request.Name, request.Description, request.Permissions, ct);

    public Task<Result> Handle(UpdateRoleCommand request, CancellationToken ct) =>
        rbac.UpdateRoleAsync(request.RoleId, request.Name, request.Description, request.Permissions, ct);

    public Task<Result> Handle(DeleteRoleCommand request, CancellationToken ct) =>
        rbac.DeleteRoleAsync(request.RoleId, ct);

    public Task<Result> Handle(SaveRolePermissionsCommand request, CancellationToken ct) =>
        rbac.SaveRolePermissionsAsync(request.RoleId, request.Permissions, ct);

    public Task<Result> Handle(SaveUserAccessCommand request, CancellationToken ct) =>
        rbac.SaveUserAccessAsync(request.UserId, request.Roles, request.DirectPermissions, request.OrgUnitId, request.CostCenter, request.IsLockedOut, ct);

    public Task<Result> Handle(ResetUserPasswordCommand request, CancellationToken ct) =>
        rbac.ResetUserPasswordAsync(request.UserId, request.NewPassword, ct);
}
