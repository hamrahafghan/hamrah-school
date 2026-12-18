using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class SchoolMembershipService
{
    private readonly SchoolDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;

    public SchoolMembershipService(
        SchoolDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        _db = db;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    // ---------------------------------------------------------
    // Authorization
    // ---------------------------------------------------------

    private async Task EnsureCanManageSchoolAsync(
        Guid schoolId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        var actor = await _userManager.FindByIdAsync(
            actorUserId.ToString());

        if (actor is null)
            throw new UnauthorizedAccessException(
                "حساب کاربری درخواست‌کننده معتبر نیست.");

        // SystemAdmin has global access.
        if (await _userManager.IsInRoleAsync(
                actor, RoleNames.SystemAdmin))
        {
            return;
        }

        // SchoolPrincipal must have an active membership
        // and an active SchoolPrincipal role in this school.
        var isSchoolPrincipal =
            await (
                from membershipRole in _db.MembershipRoles
                join membership in _db.SchoolUserMemberships
                    on membershipRole.MembershipId equals membership.Id
                join role in _db.Roles
                    on membershipRole.RoleId equals role.Id
                where membership.UserId == actorUserId
                      && membership.SchoolId == schoolId
                      && membership.IsActive
                      && membershipRole.IsActive
                      && role.Name == RoleNames.SchoolPrincipal
                select membershipRole.Id
            ).AnyAsync(cancellationToken);

        if (!isSchoolPrincipal)
        {
            throw new UnauthorizedAccessException(
                "شما صلاحیت مدیریت عضویت‌های این مکتب را ندارید.");
        }
    }

    private async Task EnsureMembershipAccessAsync(
        Guid schoolId,
        Guid membershipId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        await EnsureCanManageSchoolAsync(
            schoolId,
            actorUserId,
            cancellationToken);

        var exists = await _db.SchoolUserMemberships
            .AnyAsync(
                x => x.Id == membershipId &&
                     x.SchoolId == schoolId,
                cancellationToken);

        if (!exists)
            throw new KeyNotFoundException(
                "عضویت مورد نظر پیدا نشد.");
    }

    // ---------------------------------------------------------
    // Create membership
    // ---------------------------------------------------------

    public async Task<SchoolMembershipDto> CreateAsync(
    Guid schoolId,
    Guid actorUserId,
    CreateSchoolMembershipRequest request,
    CancellationToken cancellationToken = default)
{
    await using var transaction =
        await _db.Database.BeginTransactionAsync(cancellationToken);

    await EnsureCanManageSchoolAsync(
        schoolId,
        actorUserId,
        cancellationToken);

    var schoolExists = await _db.Schools
        .AnyAsync(x => x.Id == schoolId, cancellationToken);

    if (!schoolExists)
        throw new KeyNotFoundException("مکتب پیدا نشد.");

    var user = await _userManager.FindByIdAsync(
        request.UserId.ToString());

    if (user is null)
        throw new KeyNotFoundException(
            "حساب کاربری مورد نظر پیدا نشد.");

    var existingMembership = await _db.SchoolUserMemberships
        .AnyAsync(
            x => x.UserId == request.UserId &&
                 x.SchoolId == schoolId,
            cancellationToken);

    if (existingMembership)
    {
        throw new InvalidOperationException(
            "این کاربر قبلاً در این مکتب عضویت دارد. " +
            "برای عضویت غیرفعال، از عملیات فعال‌سازی استفاده کنید.");
    }

    if (request.TeacherId.HasValue)
    {
        var teacherExists = await _db.Teachers
            .AnyAsync(
                x => x.Id == request.TeacherId.Value &&
                     x.SchoolId == schoolId,
                cancellationToken);

        if (!teacherExists)
            throw new ArgumentException(
                "استاد انتخاب‌شده متعلق به این مکتب نیست.");
    }

    var requestedRoles = NormalizeRoleNames(request.Roles);

    await ValidateRoleAssignmentsAsync(
        requestedRoles,
        actorUserId,
        cancellationToken);

    var now = DateTime.UtcNow;

    var membership = new SchoolUserMembership
    {
        Id = Guid.NewGuid(),
        UserId = request.UserId,
        SchoolId = schoolId,
        TeacherId = request.TeacherId,
        IsActive = true,
        CreatedAt = now,
        DeactivatedAt = null
    };

    _db.SchoolUserMemberships.Add(membership);

    _db.SchoolUserMembershipStatusHistories.Add(
        new SchoolUserMembershipStatusHistory
        {
            Id = Guid.NewGuid(),
            MembershipId = membership.Id,
            PreviousIsActive = null,
            NewIsActive = true,
            ChangedAtUtc = now,
            ChangedByUserId = actorUserId,
            Reason = NormalizeReason(request.Reason)
        });

    foreach (var roleName in requestedRoles)
    {
        await AddRoleInternalAsync(
            membership.Id,
            roleName,
            actorUserId,
            now,
            cancellationToken);
    }

    await _db.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    return await GetDtoAsync(
        membership,
        cancellationToken);
}

public async Task<IReadOnlyList<SchoolMembershipDto>> GetAllAsync(
        Guid schoolId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        await EnsureCanManageSchoolAsync(
            schoolId,
            actorUserId,
            cancellationToken);

        var memberships = await _db.SchoolUserMemberships
            .Where(x => x.SchoolId == schoolId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        var result = new List<SchoolMembershipDto>();

        foreach (var membership in memberships)
        {
            result.Add(await GetDtoAsync(
                membership,
                cancellationToken));
        }

        return result;
    }

    public async Task<SchoolMembershipDto> GetByIdAsync(
        Guid schoolId,
        Guid membershipId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        await EnsureMembershipAccessAsync(
            schoolId,
            membershipId,
            actorUserId,
            cancellationToken);

        var membership = await _db.SchoolUserMemberships
            .FirstAsync(
                x => x.Id == membershipId &&
                     x.SchoolId == schoolId,
                cancellationToken);

        return await GetDtoAsync(
            membership,
            cancellationToken);
    }

    // ---------------------------------------------------------
    // Activate / Deactivate membership
    // ---------------------------------------------------------

    public async Task<SchoolMembershipDto> ChangeStatusAsync(
    Guid schoolId,
    Guid membershipId,
    Guid actorUserId,
    ChangeSchoolMembershipStatusRequest request,
    CancellationToken cancellationToken = default)
{
    await using var transaction =
        await _db.Database.BeginTransactionAsync(cancellationToken);

    await EnsureMembershipAccessAsync(
        schoolId,
        membershipId,
        actorUserId,
        cancellationToken);

    var membership = await _db.SchoolUserMemberships
        .FirstAsync(
            x => x.Id == membershipId &&
                 x.SchoolId == schoolId,
            cancellationToken);

    if (membership.IsActive == request.IsActive)
    {
        await transaction.CommitAsync(cancellationToken);

        return await GetDtoAsync(
            membership,
            cancellationToken);
    }

    var now = DateTime.UtcNow;
    var previousStatus = membership.IsActive;

    membership.IsActive = request.IsActive;
    membership.DeactivatedAt = request.IsActive ? null : now;

    _db.SchoolUserMembershipStatusHistories.Add(
        new SchoolUserMembershipStatusHistory
        {
            Id = Guid.NewGuid(),
            MembershipId = membership.Id,
            PreviousIsActive = previousStatus,
            NewIsActive = request.IsActive,
            ChangedAtUtc = now,
            ChangedByUserId = actorUserId,
            Reason = NormalizeReason(request.Reason)
        });

    await _db.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    return await GetDtoAsync(
        membership,
        cancellationToken);
}

public async Task<SchoolMembershipDto> AssignRoleAsync(
    Guid schoolId,
    Guid membershipId,
    Guid actorUserId,
    ChangeMembershipRoleRequest request,
    CancellationToken cancellationToken = default)
{
    await using var transaction =
        await _db.Database.BeginTransactionAsync(cancellationToken);

    await EnsureMembershipAccessAsync(
        schoolId,
        membershipId,
        actorUserId,
        cancellationToken);

    var membership = await _db.SchoolUserMemberships
        .FirstAsync(
            x => x.Id == membershipId &&
                 x.SchoolId == schoolId,
            cancellationToken);

    if (!membership.IsActive)
        throw new InvalidOperationException(
            "به عضویت غیرفعال نمی‌توان نقش جدید اختصاص داد.");

    var roleName = NormalizeRoleName(request.RoleName);

    await ValidateRoleAssignmentsAsync(
        [roleName],
        actorUserId,
        cancellationToken);

    var alreadyAssigned = await (
        from membershipRole in _db.MembershipRoles
        join role in _db.Roles
            on membershipRole.RoleId equals role.Id
        where membershipRole.MembershipId == membershipId
              && membershipRole.IsActive
              && role.Name == roleName
        select membershipRole.Id
    ).AnyAsync(cancellationToken);

    if (alreadyAssigned)
        throw new InvalidOperationException(
            "این نقش قبلاً به عضویت اختصاص داده شده است.");

    await AddRoleInternalAsync(
        membershipId,
        roleName,
        actorUserId,
        DateTime.UtcNow,
        cancellationToken);

    await _db.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    return await GetDtoAsync(
        membership,
        cancellationToken);
}

public async Task<SchoolMembershipDto> RevokeRoleAsync(
    Guid schoolId,
    Guid membershipId,
    Guid actorUserId,
    string roleName,
    CancellationToken cancellationToken = default)
{
    await using var transaction =
        await _db.Database.BeginTransactionAsync(cancellationToken);

    await EnsureMembershipAccessAsync(
        schoolId,
        membershipId,
        actorUserId,
        cancellationToken);

    roleName = NormalizeRoleName(roleName);

    await ValidateRoleAssignmentsAsync(
        [roleName],
        actorUserId,
        cancellationToken);

    var membership = await _db.SchoolUserMemberships
        .FirstAsync(
            x => x.Id == membershipId &&
                 x.SchoolId == schoolId,
            cancellationToken);

    var role = await _roleManager.FindByNameAsync(roleName);

    if (role is null)
        throw new KeyNotFoundException("نقش مورد نظر پیدا نشد.");

    var membershipRole = await _db.MembershipRoles
        .FirstOrDefaultAsync(
            x => x.MembershipId == membershipId &&
                 x.RoleId == role.Id &&
                 x.IsActive,
            cancellationToken);

    if (membershipRole is null)
        throw new KeyNotFoundException(
            "نقش فعال مورد نظر در این عضویت پیدا نشد.");

    membershipRole.IsActive = false;
    membershipRole.RevokedAtUtc = DateTime.UtcNow;
    membershipRole.RevokedByUserId = actorUserId;

    await _db.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    return await GetDtoAsync(
        membership,
        cancellationToken);
}

public async Task<IReadOnlyList<SchoolMembershipHistoryDto>>
        GetHistoryAsync(
            Guid schoolId,
            Guid membershipId,
            Guid actorUserId,
            CancellationToken cancellationToken = default)
    {
        await EnsureMembershipAccessAsync(
            schoolId,
            membershipId,
            actorUserId,
            cancellationToken);

        var history = await _db.SchoolUserMembershipStatusHistories
            .Where(x => x.MembershipId == membershipId)
            .OrderByDescending(x => x.ChangedAtUtc)
            .ToListAsync(cancellationToken);

        var result = new List<SchoolMembershipHistoryDto>();

        foreach (var item in history)
        {
            var changedBy = item.ChangedByUserId.HasValue
                ? await _userManager.FindByIdAsync(
                    item.ChangedByUserId.Value.ToString())
                : null;

            result.Add(new SchoolMembershipHistoryDto(
                item.Id,
                item.PreviousIsActive,
                item.NewIsActive,
                item.ChangedAtUtc,
                item.ChangedByUserId,
                changedBy?.UserName,
                item.Reason
            ));
        }

        return result;
    }

    // ---------------------------------------------------------
    // Internal helpers
    // ---------------------------------------------------------

    private async Task ValidateRoleAssignmentsAsync(
        IReadOnlyCollection<string> roleNames,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        foreach (var roleName in roleNames)
        {
            if (!RoleNames.SchoolRoles.Contains(
                    roleName,
                    StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    $"نقش «{roleName}» یک نقش معتبر مکتبی نیست.");
            }

            if (roleName == RoleNames.SchoolPrincipal)
            {
                var actor = await _userManager.FindByIdAsync(
                    actorUserId.ToString());

                if (actor is null ||
                    !await _userManager.IsInRoleAsync(
                        actor,
                        RoleNames.SystemAdmin))
                {
                    throw new UnauthorizedAccessException(
                        "فقط مدیر سیستم صلاحیت اعطا یا لغو نقش مدیر مکتب را دارد.");
                }
            }

            var roleExists = await _roleManager.RoleExistsAsync(roleName);

            if (!roleExists)
            {
                throw new InvalidOperationException(
                    $"نقش «{roleName}» در سیستم تعریف نشده است.");
            }
        }
    }

    private async Task AddRoleInternalAsync(
        Guid membershipId,
        string roleName,
        Guid actorUserId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var role = await _roleManager.FindByNameAsync(roleName);

        if (role is null)
            throw new InvalidOperationException(
                $"نقش «{roleName}» پیدا نشد.");

        _db.MembershipRoles.Add(
            new MembershipRole
            {
                Id = Guid.NewGuid(),
                MembershipId = membershipId,
                RoleId = role.Id,
                AssignedAtUtc = now,
                AssignedByUserId = actorUserId,
                IsActive = true,
                RevokedAtUtc = null,
                RevokedByUserId = null
            });
    }

    private async Task<SchoolMembershipDto> GetDtoAsync(
        SchoolUserMembership membership,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(
            membership.UserId.ToString());

        var roles = await (
            from membershipRole in _db.MembershipRoles
            join role in _db.Roles
                on membershipRole.RoleId equals role.Id
            where membershipRole.MembershipId == membership.Id
                  && membershipRole.IsActive
            orderby role.Name
            select role.Name!
        ).ToListAsync(cancellationToken);

        return new SchoolMembershipDto(
            membership.Id,
            membership.UserId,
            user?.UserName,
            user?.Email,
            membership.SchoolId,
            membership.TeacherId,
            membership.IsActive,
            membership.CreatedAt,
            membership.DeactivatedAt,
            roles
        );
    }

    private static List<string> NormalizeRoleNames(
        IEnumerable<string>? roles)
    {
        if (roles is null)
            return [];

        return roles
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeRoleName)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static string NormalizeRoleName(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            throw new ArgumentException("نام نقش الزامی است.");

        return roleName.Trim();
    }

    private static string? NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return null;

        reason = reason.Trim();

        if (reason.Length > 500)
            throw new ArgumentException(
                "دلیل تغییر نباید بیشتر از ۵۰۰ حرف باشد.");

        return reason;
    }
}

// -------------------------------------------------------------
// Request and response models
// -------------------------------------------------------------

public sealed record CreateSchoolMembershipRequest(
    Guid UserId,
    Guid? TeacherId,
    List<string>? Roles,
    string? Reason
);

public sealed record ChangeSchoolMembershipStatusRequest(
    bool IsActive,
    string? Reason
);

public sealed record ChangeMembershipRoleRequest(
    string RoleName
);

public sealed record SchoolMembershipDto(
    Guid Id,
    Guid UserId,
    string? UserName,
    string? Email,
    Guid SchoolId,
    Guid? TeacherId,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? DeactivatedAt,
    IReadOnlyList<string> Roles
);

public sealed record SchoolMembershipHistoryDto(
    Guid Id,
    bool? PreviousIsActive,
    bool NewIsActive,
    DateTime ChangedAtUtc,
    Guid? ChangedByUserId,
    string? ChangedByUserName,
    string? Reason
);