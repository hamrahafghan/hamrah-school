using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class SchoolAccessService
{
    private readonly SchoolDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    private static readonly string[] SectionViewerRoles =
    [
        RoleNames.Teacher,
        RoleNames.HeadTeacher,
        RoleNames.TeachingDirector,
        RoleNames.SchoolPrincipal,
        RoleNames.EducationSupervisor
    ];

    private static readonly string[] SectionManagerRoles =
    [
        RoleNames.HeadTeacher,
        RoleNames.TeachingDirector,
        RoleNames.SchoolPrincipal
    ];

    public SchoolAccessService(
        SchoolDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public Task<bool> CanViewSectionsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolAccessAsync(
            schoolId,
            userId,
            SectionViewerRoles,
            cancellationToken);
    }

    public Task<bool> CanManageSectionsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolAccessAsync(
            schoolId,
            userId,
            SectionManagerRoles,
            cancellationToken);
    }

    private async Task<bool> HasSchoolAccessAsync(
        Guid schoolId,
        Guid userId,
        IReadOnlyCollection<string> allowedRoles,
        CancellationToken cancellationToken)
    {
        if (schoolId == Guid.Empty || userId == Guid.Empty)
            return false;

        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return false;

        // نقش سراسری مدیر سیستم
        if (await _userManager.IsInRoleAsync(
                user,
                RoleNames.SystemAdmin))
        {
            return true;
        }

        // نقش مکتبی باید در عضویت فعال همان مکتب فعال باشد.
        return await (
            from membership in _db.SchoolUserMemberships
            join membershipRole in _db.MembershipRoles
                on membership.Id equals membershipRole.MembershipId
            join role in _db.Roles
                on membershipRole.RoleId equals role.Id
            where membership.UserId == userId
                  && membership.SchoolId == schoolId
                  && membership.IsActive
                  && membershipRole.IsActive
                  && role.Name != null
                  && allowedRoles.Contains(role.Name)
            select membershipRole.Id
        ).AnyAsync(cancellationToken);
    }
}
