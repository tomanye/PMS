using BSC.Application.Abstractions;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BSC.Web.TagHelpers;

/// <summary>
/// Centralized PermissionGuard component for Razor views.
/// Wraps interactive elements via &lt;permission-guard&gt; or bsc-* attributes
/// and automatically suppresses or disables them when the active session lacks permissions.
/// </summary>
[HtmlTargetElement("permission-guard")]
[HtmlTargetElement("*", Attributes = "bsc-permission")]
[HtmlTargetElement("*", Attributes = "bsc-any-permission")]
[HtmlTargetElement("*", Attributes = "bsc-all-permissions")]
[HtmlTargetElement("*", Attributes = "bsc-role")]
public sealed class PermissionGuardTagHelper(ICurrentUserContext currentUser) : TagHelper
{
    private static readonly char[] Separators = [',', '|', ';'];

    [HtmlAttributeName("require-permission")]
    public string? RequirePermission { get; set; }

    [HtmlAttributeName("bsc-permission")]
    public string? BscPermission { get; set; }

    [HtmlAttributeName("require-any")]
    public string? RequireAny { get; set; }

    [HtmlAttributeName("bsc-any-permission")]
    public string? BscAnyPermission { get; set; }

    [HtmlAttributeName("require-all")]
    public string? RequireAll { get; set; }

    [HtmlAttributeName("bsc-all-permissions")]
    public string? BscAllPermissions { get; set; }

    [HtmlAttributeName("require-role")]
    public string? RequireRole { get; set; }

    [HtmlAttributeName("bsc-role")]
    public string? BscRole { get; set; }

    [HtmlAttributeName("mode")]
    public string? Mode { get; set; }

    [HtmlAttributeName("bsc-permission-mode")]
    public string? BscPermissionMode { get; set; }

    [HtmlAttributeName("as-tag")]
    public string? AsTag { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var isWrapperElement = string.Equals(output.TagName, "permission-guard", StringComparison.OrdinalIgnoreCase);

        if (!IsAuthorized())
        {
            var resolvedMode = (Mode ?? BscPermissionMode ?? "hide").Trim();
            if (string.Equals(resolvedMode, "disable", StringComparison.OrdinalIgnoreCase))
            {
                if (isWrapperElement)
                {
                    output.TagName = string.IsNullOrWhiteSpace(AsTag) ? "span" : AsTag.Trim();
                }
                output.Attributes.SetAttribute("disabled", "disabled");
                output.Attributes.SetAttribute("aria-disabled", "true");
                output.Attributes.SetAttribute("data-permission-denied", "true");
            }
            else
            {
                output.SuppressOutput();
                return;
            }
        }
        else if (isWrapperElement)
        {
            output.TagName = string.IsNullOrWhiteSpace(AsTag) ? null : AsTag.Trim();
        }

        StripCustomAttributes(output);
    }

    public bool IsAuthorized()
    {
        if (!currentUser.IsAuthenticated)
            return false;

        var singlePerm = (RequirePermission ?? BscPermission)?.Trim();
        if (!string.IsNullOrWhiteSpace(singlePerm) && !currentUser.HasPermission(singlePerm))
            return false;

        var anyPerms = SplitTokens(RequireAny ?? BscAnyPermission);
        if (anyPerms.Length > 0 && !currentUser.HasAnyPermission(anyPerms))
            return false;

        var allPerms = SplitTokens(RequireAll ?? BscAllPermissions);
        if (allPerms.Length > 0 && !allPerms.All(currentUser.HasPermission))
            return false;

        var roles = SplitTokens(RequireRole ?? BscRole);
        if (roles.Length > 0 && !roles.Any(currentUser.IsInRole))
            return false;

        return true;
    }

    private static string[] SplitTokens(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void StripCustomAttributes(TagHelperOutput output)
    {
        string[] customAttrs =
        [
            "require-permission", "bsc-permission",
            "require-any", "bsc-any-permission",
            "require-all", "bsc-all-permissions",
            "require-role", "bsc-role",
            "mode", "bsc-permission-mode", "as-tag"
        ];
        foreach (var name in customAttrs)
            output.Attributes.RemoveAll(name);
    }
}
