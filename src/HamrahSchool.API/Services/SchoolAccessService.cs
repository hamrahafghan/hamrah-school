using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class SchoolAccessService
{
    private readonly SchoolDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    private static readonly string[] SchoolViewerRoles =
    [
        RoleNames.Teacher,
        RoleNames.HeadTeacher,
        RoleNames.TeachingDirector,
        RoleNames.SchoolPrincipal,
        RoleNames.EducationSupervisor
    ];

    private static readonly string[] SchoolManagerRoles =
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
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public Task<bool> CanManageSectionsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolManagerRoles, cancellationToken);
    }

    public Task<bool> CanViewAcademicYearsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public Task<bool> CanManageAcademicYearsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId,
            userId,
            [RoleNames.SchoolPrincipal],
            cancellationToken);
    }

    public Task<bool> CanManageCurriculumPlansAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId,
            userId,
            [RoleNames.SchoolPrincipal],
            cancellationToken);
    }

    public Task<bool> CanReviewCurriculumPlansAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId,
            userId,
            [RoleNames.EducationSupervisor],
            cancellationToken,
            allowSystemAdmin: false);
    }

    public Task<bool> CanViewAcademicCalendarAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public Task<bool> CanManageAcademicCalendarAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId,
            userId,
            [RoleNames.SchoolPrincipal],
            cancellationToken);
    }

    public async Task<bool> CanManageGlobalAcademicCalendarAsync(
        Guid userId)
    {
        if (userId == Guid.Empty)
            return false;

        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user is not null &&
               await _userManager.IsInRoleAsync(user, RoleNames.SystemAdmin);
    }

    public Task<bool> CanViewStudentsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public Task<bool> CanManageStudentsAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolManagerRoles, cancellationToken);
    }

    public Task<bool> CanViewTeachersAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public Task<bool> CanManageTeachersAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolManagerRoles, cancellationToken);
    }

    public Task<bool> CanAccessSchoolAsync(
        Guid schoolId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return HasSchoolRoleAsync(
            schoolId, userId, SchoolViewerRoles, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetAccessibleSchoolIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return [];

        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return [];

        if (await _userManager.IsInRoleAsync(user, RoleNames.SystemAdmin))
        {
            return await _db.Schools
                .AsNoTracking()
                .Select(school => school.Id)
                .ToListAsync(cancellationToken);
        }

        return await (
            from membership in _db.SchoolUserMemberships
            join membershipRole in _db.MembershipRoles
                on membership.Id equals membershipRole.MembershipId
            join role in _db.Roles
                on membershipRole.RoleId equals role.Id
            where membership.UserId == userId
                  && membership.IsActive
                  && membershipRole.IsActive
                  && role.Name != null
                  && SchoolViewerRoles.Contains(role.Name)
            select membership.SchoolId
        )
        .Distinct()
        .ToListAsync(cancellationToken);
    }

    private async Task<bool> HasSchoolRoleAsync(
        Guid schoolId,
        Guid userId,
        IReadOnlyCollection<string> allowedRoles,
        CancellationToken cancellationToken,
        bool allowSystemAdmin = true)
    {
        if (schoolId == Guid.Empty || userId == Guid.Empty)
            return false;

        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return false;

        if (await _userManager.IsInRoleAsync(user, RoleNames.SystemAdmin))
            return allowSystemAdmin;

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
