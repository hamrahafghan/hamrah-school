using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class SubjectMarkSheetAccessService
{
    private readonly SchoolDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SchoolAccessService _schoolAccess;

    public SubjectMarkSheetAccessService(
        SchoolDbContext db,
        UserManager<ApplicationUser> userManager,
        SchoolAccessService schoolAccess)
    {
        _db = db;
        _userManager = userManager;
        _schoolAccess = schoolAccess;
    }

    public async Task<bool> CanCreateAsync(
        Guid userId,
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetContextAsync(
            academicYearId,
            classSectionId,
            gradeSubjectId,
            requireActiveCurriculum: true,
            cancellationToken);

        if (context is null || teacherId == Guid.Empty)
            return false;

        if (await IsSystemAdminAsync(userId))
            return await IsActiveTeacherInSchoolAsync(
                teacherId, context.SchoolId, cancellationToken);

        if (await HasAnyActiveSchoolRoleAsync(
                userId,
                context.SchoolId,
                [
                    RoleNames.SchoolPrincipal,
                    RoleNames.HeadTeacher,
                    RoleNames.TeachingDirector,
                    RoleNames.EducationSupervisor
                ],
                cancellationToken))
        {
            return false;
        }

        if (!await HasActiveSchoolRoleAsync(
                userId, context.SchoolId, RoleNames.Teacher, cancellationToken))
        {
            return false;
        }

        var actorTeacherId = await GetMembershipTeacherIdAsync(
            userId, context.SchoolId, cancellationToken);

        return actorTeacherId == teacherId &&
               await HasTeachingAssignmentAsync(
                   teacherId,
                   context.SchoolId,
                   academicYearId,
                   classSectionId,
                   gradeSubjectId,
                   cancellationToken);
    }

    public async Task<bool> CanViewAsync(
        Guid userId,
        SubjectMarkSheet markSheet,
        CancellationToken cancellationToken = default)
    {
        var context = await GetContextAsync(
            markSheet.AcademicYearId,
            markSheet.ClassSectionId,
            markSheet.GradeSubjectId,
            requireActiveCurriculum: false,
            cancellationToken);

        if (context is null ||
            !await TeacherBelongsToSchoolAsync(
                markSheet.TeacherId, context.SchoolId, cancellationToken) ||
            !await _schoolAccess.CanAccessSchoolAsync(
                context.SchoolId, userId, cancellationToken))
        {
            return false;
        }

        if (await IsSystemAdminAsync(userId))
            return true;

        if (await HasAnyActiveSchoolRoleAsync(
                userId,
                context.SchoolId,
                [
                    RoleNames.SchoolPrincipal,
                    RoleNames.HeadTeacher,
                    RoleNames.TeachingDirector,
                    RoleNames.EducationSupervisor
                ],
                cancellationToken))
        {
            return true;
        }

        if (await HasActiveSchoolRoleAsync(
                userId,
                context.SchoolId,
                RoleNames.Teacher,
                cancellationToken))
        {
            var teacherId = await GetMembershipTeacherIdAsync(
                userId, context.SchoolId, cancellationToken);

            return teacherId == markSheet.TeacherId &&
                   await HasTeachingAssignmentAsync(
                       markSheet.TeacherId,
                       context.SchoolId,
                       markSheet.AcademicYearId,
                       markSheet.ClassSectionId,
                       markSheet.GradeSubjectId,
                       cancellationToken);
        }

        return true;
    }

    public async Task<bool> CanEditAsync(
        Guid userId,
        SubjectMarkSheet markSheet,
        CancellationToken cancellationToken = default)
    {
        var context = await GetContextAsync(
            markSheet.AcademicYearId,
            markSheet.ClassSectionId,
            markSheet.GradeSubjectId,
            requireActiveCurriculum: false,
            cancellationToken);

        if (context is null ||
            !await TeacherBelongsToSchoolAsync(
                markSheet.TeacherId, context.SchoolId, cancellationToken) ||
            !await _schoolAccess.CanAccessSchoolAsync(
                context.SchoolId, userId, cancellationToken))
        {
            return false;
        }

        if (await IsSystemAdminAsync(userId))
            return true;

        if (await HasActiveSchoolRoleAsync(
                userId,
                context.SchoolId,
                RoleNames.EducationSupervisor,
                cancellationToken))
        {
            return true;
        }

        if (await HasAnyActiveSchoolRoleAsync(
                userId,
                context.SchoolId,
                [
                    RoleNames.SchoolPrincipal,
                    RoleNames.HeadTeacher,
                    RoleNames.TeachingDirector
                ],
                cancellationToken))
        {
            return false;
        }

        if (!await HasActiveSchoolRoleAsync(
                userId, context.SchoolId, RoleNames.Teacher, cancellationToken))
        {
            return false;
        }

        var teacherId = await GetMembershipTeacherIdAsync(
            userId, context.SchoolId, cancellationToken);

        return teacherId == markSheet.TeacherId &&
               await HasTeachingAssignmentAsync(
                   markSheet.TeacherId,
                   context.SchoolId,
                   markSheet.AcademicYearId,
                   markSheet.ClassSectionId,
                   markSheet.GradeSubjectId,
                   cancellationToken);
    }

    public async Task<bool> CanViewSchoolAsync(
        Guid userId,
        Guid schoolId,
        CancellationToken cancellationToken = default)
    {
        return await _schoolAccess.CanAccessSchoolAsync(
            schoolId, userId, cancellationToken);
    }

    private async Task<MarkSheetContext?> GetContextAsync(
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        bool requireActiveCurriculum,
        CancellationToken cancellationToken)
    {
        var year = await _db.AcademicYears
            .AsNoTracking()
            .Where(x => x.Id == academicYearId)
            .Select(x => new { x.Id, x.SchoolId, x.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (year is null)
            return null;

        var sectionGradeNumber = await (
            from section in _db.ClassSections.AsNoTracking()
            join grade in _db.Grades.AsNoTracking()
                on section.GradeId equals grade.Id
            where section.Id == classSectionId &&
                  section.AcademicYearId == academicYearId
            select (int?)grade.GradeNumber
        ).FirstOrDefaultAsync(cancellationToken);

        if (sectionGradeNumber is null)
            return null;

        var subjectContext = await (
            from gradeSubject in _db.GradeSubjects.AsNoTracking()
            join curriculum in _db.CurriculumPlans.AsNoTracking()
                on gradeSubject.CurriculumPlanId equals curriculum.Id
            join subject in _db.Subjects.AsNoTracking()
                on gradeSubject.SubjectId equals subject.Id
            where gradeSubject.Id == gradeSubjectId &&
                  gradeSubject.GradeNumber == sectionGradeNumber.Value &&
                  curriculum.SchoolId == year.SchoolId &&
                  curriculum.AcademicYearId == year.Id
            select new
            {
                GradeSubjectIsActive = gradeSubject.IsActive,
                CurriculumStatus = curriculum.Status,
                SubjectIsActive = subject.IsActive
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (subjectContext is null ||
            (requireActiveCurriculum &&
             (!subjectContext.GradeSubjectIsActive ||
              subjectContext.CurriculumStatus != CurriculumPlanStatus.Approved ||
              !subjectContext.SubjectIsActive)))
        {
            return null;
        }

        return new MarkSheetContext(year.SchoolId);
    }

    private async Task<bool> HasTeachingAssignmentAsync(
        Guid teacherId,
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        CancellationToken cancellationToken)
    {
        return await (
            from assignment in _db.TeacherAssignments.AsNoTracking()
            join year in _db.AcademicYears.AsNoTracking()
                on assignment.AcademicYearId equals year.Id
            join section in _db.ClassSections.AsNoTracking()
                on assignment.ClassSectionId equals section.Id
            join teacher in _db.Teachers.AsNoTracking()
                on assignment.TeacherId equals teacher.Id
            where assignment.IsActive &&
                  assignment.TeacherId == teacherId &&
                  assignment.AcademicYearId == academicYearId &&
                  assignment.ClassSectionId == classSectionId &&
                  assignment.GradeSubjectId == gradeSubjectId &&
                  year.SchoolId == schoolId &&
                  section.AcademicYearId == academicYearId &&
                  teacher.SchoolId == schoolId &&
                  teacher.IsActive
            select assignment.Id
        ).AnyAsync(cancellationToken);
    }

    private async Task<Guid?> GetMembershipTeacherIdAsync(
        Guid userId,
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        return await _db.SchoolUserMemberships
            .AsNoTracking()
            .Where(x => x.UserId == userId &&
                        x.SchoolId == schoolId &&
                        x.IsActive)
            .Select(x => x.TeacherId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<bool> HasActiveSchoolRoleAsync(
        Guid userId,
        Guid schoolId,
        string roleName,
        CancellationToken cancellationToken)
    {
        return await (
            from membership in _db.SchoolUserMemberships.AsNoTracking()
            join membershipRole in _db.MembershipRoles.AsNoTracking()
                on membership.Id equals membershipRole.MembershipId
            join role in _db.Roles.AsNoTracking()
                on membershipRole.RoleId equals role.Id
            where membership.UserId == userId &&
                  membership.SchoolId == schoolId &&
                  membership.IsActive &&
                  membershipRole.IsActive &&
                  role.Name == roleName
            select membershipRole.Id
        ).AnyAsync(cancellationToken);
    }

    private async Task<bool> HasAnyActiveSchoolRoleAsync(
        Guid userId,
        Guid schoolId,
        IReadOnlyCollection<string> roleNames,
        CancellationToken cancellationToken)
    {
        return await (
            from membership in _db.SchoolUserMemberships.AsNoTracking()
            join membershipRole in _db.MembershipRoles.AsNoTracking()
                on membership.Id equals membershipRole.MembershipId
            join role in _db.Roles.AsNoTracking()
                on membershipRole.RoleId equals role.Id
            where membership.UserId == userId &&
                  membership.SchoolId == schoolId &&
                  membership.IsActive &&
                  membershipRole.IsActive &&
                  role.Name != null &&
                  roleNames.Contains(role.Name)
            select membershipRole.Id
        ).AnyAsync(cancellationToken);
    }

    private async Task<bool> IsActiveTeacherInSchoolAsync(
        Guid teacherId,
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        return await _db.Teachers.AnyAsync(
            x => x.Id == teacherId && x.SchoolId == schoolId && x.IsActive,
            cancellationToken);
    }

    private async Task<bool> TeacherBelongsToSchoolAsync(
        Guid teacherId,
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        return await _db.Teachers.AnyAsync(
            x => x.Id == teacherId && x.SchoolId == schoolId,
            cancellationToken);
    }

    private async Task<bool> IsSystemAdminAsync(Guid userId)
    {
        if (userId == Guid.Empty)
            return false;

        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user is not null &&
               await _userManager.IsInRoleAsync(user, RoleNames.SystemAdmin);
    }

    private sealed record MarkSheetContext(Guid SchoolId);
}
