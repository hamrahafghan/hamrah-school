using System.Security.Claims;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace HamrahSchool.API.Authorization;

public sealed class SystemAdminRequirement : IAuthorizationRequirement
{
}

public sealed class SystemAdminAuthorizationHandler
    : AuthorizationHandler<SystemAdminRequirement>
{
    private readonly UserManager<ApplicationUser> _userManager;

    public SystemAdminAuthorizationHandler(
        UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        SystemAdminRequirement requirement)
    {
        var userIdValue =
            context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            context.Fail();
            return;
        }

        var user = await _userManager.FindByIdAsync(
            userId.ToString());

        if (user is null || !user.IsActive)
        {
            context.Fail();
            return;
        }

        var isSystemAdmin = await _userManager.IsInRoleAsync(
            user,
            RoleNames.SystemAdmin);

        if (isSystemAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        context.Fail();
    }
}