using HamrahSchool.API.Contracts.TeacherTeaching;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class TeacherTeachingService
{
    private readonly SchoolDbContext _db;

    public TeacherTeachingService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<List<TeacherSubjectSpecialtyResponse>> GetSpecialtiesAsync(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        await EnsureTeacherExistsAsync(
            schoolId, teacherId, cancellationToken);

        return await (
            from specialty in _db.TeacherSubjectSpecialties.AsNoTracking()
            join subject in _db.Subjects.AsNoTracking()
                on specialty.SubjectId equals subject.Id
            where specialty.TeacherId == teacherId
            orderby subject.Name
            select new TeacherSubjectSpecialtyResponse(
                specialty.Id,
                specialty.TeacherId,
                specialty.SubjectId,
                subject.Code,
                subject.Name,
                specialty.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<TeacherSubjectSpecialtyResponse> AddSpecialtyAsync(
        Guid schoolId,
        Guid teacherId,
        CreateTeacherSubjectSpecialtyRequest request,
        CancellationToken cancellationToken = default)
    {
        await EnsureTeacherExistsAsync(
            schoolId, teacherId, cancellationToken);

        if (request.SubjectId == Guid.Empty)
            throw new ArgumentException("مضمون معتبر نیست.");

        var subject = await _db.Subjects.FirstOrDefaultAsync(
            x => x.Id == request.SubjectId && x.IsActive,
            cancellationToken);

        if (subject == null)
            throw new KeyNotFoundException("مضمون فعال موردنظر پیدا نشد.");

        var existing = await _db.TeacherSubjectSpecialties
            .FirstOrDefaultAsync(
                x => x.TeacherId == teacherId &&
                     x.SubjectId == request.SubjectId,
                cancellationToken);

        if (existing != null)
        {
            if (existing.IsActive)
                throw new InvalidOperationException(
                    "این تخصص قبلاً برای استاد ثبت شده است.");

            existing.Activate();
            await _db.SaveChangesAsync(cancellationToken);

            return ToSpecialtyResponse(existing, subject);
        }

        var specialty = new TeacherSubjectSpecialty(
            teacherId,
            request.SubjectId);

        _db.TeacherSubjectSpecialties.Add(specialty);

        await _db.SaveChangesAsync(cancellationToken);

        return ToSpecialtyResponse(specialty, subject);
    }

    public async Task<bool> DeactivateSpecialtyAsync(
        Guid schoolId,
        Guid teacherId,
        Guid specialtyId,
        CancellationToken cancellationToken = default)
    {
        await EnsureTeacherExistsAsync(
            schoolId, teacherId, cancellationToken);

        var specialty = await _db.TeacherSubjectSpecialties
            .FirstOrDefaultAsync(
                x => x.Id == specialtyId &&
                     x.TeacherId == teacherId,
                cancellationToken);

        if (specialty == null)
            return false;

        if (!specialty.IsActive)
            return true;

        var hasActiveAssignments = await (
            from assignment in _db.TeacherAssignments
            join gradeSubject in _db.GradeSubjects
                on assignment.GradeSubjectId equals gradeSubject.Id
            where assignment.TeacherId == teacherId &&
                  assignment.IsActive &&
                  gradeSubject.SubjectId == specialty.SubjectId
            select assignment.Id)
            .AnyAsync(cancellationToken);

        if (hasActiveAssignments)
            throw new InvalidOperationException(
                "این تخصص دارای تخصیص فعال است؛ ابتدا تخصیص‌های استاد را لغو کنید.");

        specialty.Deactivate();

        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<TeacherAssignmentResponse>> GetAssignmentsAsync(
        Guid schoolId,
        Guid academicYearId,
        CancellationToken cancellationToken = default)
    {
        var yearExists = await _db.AcademicYears.AnyAsync(
            x => x.Id == academicYearId && x.SchoolId == schoolId,
            cancellationToken);

        if (!yearExists)
            throw new KeyNotFoundException("سال تعلیمی در این مکتب پیدا نشد.");

        return await (
            from assignment in _db.TeacherAssignments.AsNoTracking()
            join section in _db.ClassSections.AsNoTracking()
                on assignment.ClassSectionId equals section.Id
            join grade in _db.Grades.AsNoTracking()
                on section.GradeId equals grade.Id
            join gradeSubject in _db.GradeSubjects.AsNoTracking()
                on assignment.GradeSubjectId equals gradeSubject.Id
            join subject in _db.Subjects.AsNoTracking()
                on gradeSubject.SubjectId equals subject.Id
            join teacher in _db.Teachers.AsNoTracking()
                on assignment.TeacherId equals teacher.Id
            where assignment.AcademicYearId == academicYearId &&
                  assignment.IsActive &&
                  teacher.SchoolId == schoolId
            orderby grade.GradeNumber, section.Name, subject.Name
            select new TeacherAssignmentResponse(
                assignment.Id,
                assignment.AcademicYearId,
                assignment.ClassSectionId,
                section.Name,
                grade.GradeNumber,
                assignment.GradeSubjectId,
                subject.Id,
                subject.Name,
                gradeSubject.WeeklyHours,
                teacher.Id,
                teacher.TeacherNumber,
                teacher.FirstName + " " + teacher.LastName,
                assignment.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<TeacherAssignmentResponse> CreateAssignmentAsync(
        Guid schoolId,
        Guid teacherId,
        CreateTeacherAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AcademicYearId == Guid.Empty ||
            request.ClassSectionId == Guid.Empty ||
            request.GradeSubjectId == Guid.Empty)
        {
            throw new ArgumentException("اطلاعات تخصیص مضمون کامل نیست.");
        }

        var teacher = await _db.Teachers.FirstOrDefaultAsync(
            x => x.Id == teacherId &&
                 x.SchoolId == schoolId &&
                 x.IsActive,
            cancellationToken);

        if (teacher == null)
            throw new KeyNotFoundException("استاد فعال در این مکتب پیدا نشد.");

        var year = await _db.AcademicYears.FirstOrDefaultAsync(
            x => x.Id == request.AcademicYearId &&
                 x.SchoolId == schoolId,
            cancellationToken);

        if (year == null)
            throw new KeyNotFoundException("سال تعلیمی در این مکتب پیدا نشد.");

        var section = await (
            from s in _db.ClassSections
            join g in _db.Grades on s.GradeId equals g.Id
            where s.Id == request.ClassSectionId &&
                  s.AcademicYearId == request.AcademicYearId &&
                  s.IsActive
            select new
            {
                Section = s,
                GradeNumber = g.GradeNumber
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (section == null)
            throw new InvalidOperationException(
                "بخش صنفی فعال متعلق به این سال تعلیمی پیدا نشد.");

        if (section.GradeNumber <= 3)
            throw new InvalidOperationException(
                "برای صنف‌های اول تا سوم، تمام مضامین باید یک‌جا به استاد واجد شرایط ابتدایی تخصیص داده شوند.");

        var gradeSubject = await _db.GradeSubjects
            .FirstOrDefaultAsync(
                x => x.Id == request.GradeSubjectId &&
                     x.GradeNumber == section.GradeNumber &&
                     x.IsActive,
                cancellationToken);

        if (gradeSubject == null)
            throw new InvalidOperationException(
                "این مضمون در نصاب صنف انتخاب‌شده وجود ندارد.");

        await EnsureCurriculumMatchesAcademicYearAsync(
            gradeSubject.CurriculumPlanId,
            year.Name,
            cancellationToken);

        var subject = await _db.Subjects.FirstOrDefaultAsync(
            x => x.Id == gradeSubject.SubjectId && x.IsActive,
            cancellationToken);

        if (subject == null)
            throw new InvalidOperationException("مضمون فعال نیست.");

        var hasSpecialty = await _db.TeacherSubjectSpecialties.AnyAsync(
            x => x.TeacherId == teacherId &&
                 x.SubjectId == subject.Id &&
                 x.IsActive,
            cancellationToken);

        if (!hasSpecialty)
            throw new InvalidOperationException(
                "استاد برای تدریس این مضمون تخصص ثبت‌شده ندارد.");

        var duplicate = await _db.TeacherAssignments.AnyAsync(
            x => x.AcademicYearId == request.AcademicYearId &&
                 x.ClassSectionId == request.ClassSectionId &&
                 x.GradeSubjectId == request.GradeSubjectId &&
                 x.IsActive,
            cancellationToken);

        if (duplicate)
            throw new InvalidOperationException(
                "این مضمون قبلاً به یک استاد در این بخش صنفی تخصیص داده شده است.");

        var currentHours = await (
            from existingAssignment in _db.TeacherAssignments
            join gs in _db.GradeSubjects
                on existingAssignment.GradeSubjectId equals gs.Id
            where existingAssignment.TeacherId == teacherId &&
                  existingAssignment.AcademicYearId == request.AcademicYearId &&
                  existingAssignment.IsActive
            select (int?)gs.WeeklyHours)
            .SumAsync(cancellationToken) ?? 0;

        if (currentHours + gradeSubject.WeeklyHours >
            teacher.WeeklyTeachingHours)
        {
            throw new InvalidOperationException(
                $"ظرفیت هفتگی استاد {teacher.WeeklyTeachingHours} ساعت است؛ " +
                $"با این تخصیص مجموع ساعات به {currentHours + gradeSubject.WeeklyHours} ساعت می‌رسد.");
        }

        var assignment = new TeacherAssignment(
            request.AcademicYearId,
            request.ClassSectionId,
            request.GradeSubjectId,
            teacherId);

        _db.TeacherAssignments.Add(assignment);

        await _db.SaveChangesAsync(cancellationToken);

        return new TeacherAssignmentResponse(
            assignment.Id,
            assignment.AcademicYearId,
            assignment.ClassSectionId,
            section.Section.Name,
            section.GradeNumber,
            gradeSubject.Id,
            subject.Id,
            subject.Name,
            gradeSubject.WeeklyHours,
            teacher.Id,
            teacher.TeacherNumber,
            teacher.FirstName + " " + teacher.LastName,
            assignment.IsActive);
    }

    public async Task<List<TeacherAssignmentResponse>>
        CreatePrimaryClassroomAssignmentsAsync(
            Guid schoolId,
            Guid teacherId,
            CreatePrimaryClassroomAssignmentsRequest request,
            CancellationToken cancellationToken = default)
    {
        if (request.AcademicYearId == Guid.Empty ||
            request.ClassSectionId == Guid.Empty ||
            request.CurriculumPlanId == Guid.Empty)
            throw new ArgumentException("اطلاعات تخصیص ابتدایی کامل نیست.");

        try
        {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);

        var teacher = await _db.Teachers.FirstOrDefaultAsync(
            x => x.Id == teacherId &&
                 x.SchoolId == schoolId &&
                 x.IsActive,
            cancellationToken);

        if (teacher == null)
            throw new KeyNotFoundException("استاد فعال در این مکتب پیدا نشد.");

        if (!teacher.HasPrimaryClassroomQualification)
            throw new InvalidOperationException(
                "این استاد شرایط تدریس صنف‌های ابتدایی را ندارد.");

        var year = await _db.AcademicYears.FirstOrDefaultAsync(
            x => x.Id == request.AcademicYearId && x.SchoolId == schoolId,
            cancellationToken);

        if (year == null)
            throw new KeyNotFoundException("سال تعلیمی در این مکتب پیدا نشد.");

        var section = await (
            from s in _db.ClassSections
            join g in _db.Grades on s.GradeId equals g.Id
            where s.Id == request.ClassSectionId &&
                  s.AcademicYearId == request.AcademicYearId &&
                  s.IsActive
            select new { Section = s, GradeNumber = g.GradeNumber })
            .FirstOrDefaultAsync(cancellationToken);

        if (section == null)
            throw new InvalidOperationException(
                "بخش صنفی فعال متعلق به این سال تعلیمی پیدا نشد.");

        if (section.GradeNumber < 1 || section.GradeNumber > 3)
            throw new InvalidOperationException(
                "تخصیص گروهی ابتدایی فقط برای صنف‌های اول تا سوم قابل استفاده است.");

        await EnsureCurriculumMatchesAcademicYearAsync(
            request.CurriculumPlanId,
            year.Name,
            cancellationToken);

        var gradeSubjects = await (
            from gs in _db.GradeSubjects
            join subject in _db.Subjects on gs.SubjectId equals subject.Id
            where gs.CurriculumPlanId == request.CurriculumPlanId &&
                  gs.GradeNumber == section.GradeNumber &&
                  gs.IsActive &&
                  subject.IsActive
            orderby subject.Name
            select gs)
            .ToListAsync(cancellationToken);

        if (gradeSubjects.Count == 0)
            throw new InvalidOperationException(
                "برای این صنف در نصاب انتخاب‌شده مضمون فعالی ثبت نشده است.");

        var totalHours = gradeSubjects.Sum(x => x.WeeklyHours);
        if (totalHours != 24)
            throw new InvalidOperationException(
                $"مجموع ساعات نصاب این صنف باید ۲۴ ساعت باشد؛ مجموع فعلی {totalHours} ساعت است.");

        var existingGroup = await _db.PrimaryClassroomAssignmentGroups
            .AnyAsync(x => x.AcademicYearId == request.AcademicYearId &&
                           x.ClassSectionId == request.ClassSectionId &&
                           x.IsActive, cancellationToken);

        if (existingGroup)
            throw new InvalidOperationException(
                "برای این شعبه قبلاً تخصیص فعال ثبت شده است؛ ابتدا تخصیص‌های قبلی را لغو کنید.");

        var legacyActiveAssignments = await _db.TeacherAssignments
            .Where(x => x.AcademicYearId == request.AcademicYearId &&
                        x.ClassSectionId == request.ClassSectionId &&
                        x.IsActive && x.PrimaryClassroomAssignmentGroupId == null)
            .AnyAsync(cancellationToken);

        if (legacyActiveAssignments)
            throw new InvalidOperationException(
                "برای این بخش تخصیص ابتدایی قدیمی وجود دارد که هنوز به گروه وصل نشده است؛ ابتدا داده‌ها را بررسی کنید.");

        var currentHours = await (
            from assignment in _db.TeacherAssignments
            join gs in _db.GradeSubjects
                on assignment.GradeSubjectId equals gs.Id
            where assignment.TeacherId == teacherId &&
                  assignment.AcademicYearId == request.AcademicYearId &&
                  assignment.IsActive
            select (int?)gs.WeeklyHours)
            .SumAsync(cancellationToken) ?? 0;

        if (currentHours + totalHours > teacher.WeeklyTeachingHours)
            throw new InvalidOperationException(
                $"ظرفیت هفتگی استاد {teacher.WeeklyTeachingHours} ساعت است؛ " +
                $"با این تخصیص مجموع ساعات به {currentHours + totalHours} ساعت می‌رسد.");

        var group = new PrimaryClassroomAssignmentGroup(
            request.AcademicYearId, request.ClassSectionId, teacherId);
        _db.PrimaryClassroomAssignmentGroups.Add(group);

        foreach (var gradeSubject in gradeSubjects)
        {
            _db.TeacherAssignments.Add(new TeacherAssignment(
                request.AcademicYearId,
                request.ClassSectionId,
                gradeSubject.Id,
                teacherId,
                group.Id));
        }

        await _db.SaveChangesAsync(cancellationToken);
        group.Activate();
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var assignments = await GetAssignmentsAsync(
            schoolId, request.AcademicYearId, cancellationToken);

        return assignments
            .Where(x => x.ClassSectionId == request.ClassSectionId)
            .OrderBy(x => x.SubjectName)
            .ToList();
        }
        catch (Exception ex) when (IsSqliteAssignmentConflict(ex))
        {
            throw new InvalidOperationException(
                "این بخش همزمان به استاد دیگری تخصیص یافت یا دیتابیس موقتاً مشغول است؛ فهرست را تازه‌سازی و دوباره تلاش کنید.", ex);
        }
    }

    public async Task<bool> DeactivatePrimaryClassroomAssignmentsAsync(
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        CancellationToken cancellationToken = default)
    {
        var yearExists = await _db.AcademicYears.AnyAsync(
            x => x.Id == academicYearId && x.SchoolId == schoolId,
            cancellationToken);

        if (!yearExists)
            throw new KeyNotFoundException("سال تعلیمی در این مکتب پیدا نشد.");

        var section = await (
            from s in _db.ClassSections
            join grade in _db.Grades on s.GradeId equals grade.Id
            where s.Id == classSectionId &&
                  s.AcademicYearId == academicYearId &&
                  s.IsActive
            select new { s.Id, grade.GradeNumber })
            .FirstOrDefaultAsync(cancellationToken);

        if (section == null)
            throw new KeyNotFoundException("شعبه فعال در این سال تعلیمی پیدا نشد.");

        if (section.GradeNumber < 1 || section.GradeNumber > 3)
            throw new InvalidOperationException(
                "لغو گروهی فقط برای صنف‌های اول تا سوم قابل استفاده است.");

        try
        {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);

        var group = await _db.PrimaryClassroomAssignmentGroups
            .FirstOrDefaultAsync(x => x.AcademicYearId == academicYearId &&
                                      x.ClassSectionId == classSectionId &&
                                      x.IsActive, cancellationToken);
        if (group is null)
        {
            var activeRowsWithoutGroup = await _db.TeacherAssignments.AnyAsync(
                x => x.AcademicYearId == academicYearId &&
                     x.ClassSectionId == classSectionId && x.IsActive,
                cancellationToken);
            if (activeRowsWithoutGroup)
                throw new InvalidOperationException(
                    "برای این بخش تخصیص فعال بدون گروه وجود دارد؛ لغو خودکار انجام نشد.");
            return false;
        }

        var activeRowsOutsideGroup = await _db.TeacherAssignments.AnyAsync(
            x => x.AcademicYearId == academicYearId &&
                 x.ClassSectionId == classSectionId && x.IsActive &&
                 x.PrimaryClassroomAssignmentGroupId != group.Id,
            cancellationToken);
        if (activeRowsOutsideGroup)
            throw new InvalidOperationException(
                "برای این بخش ردیف فعال خارج از گروه وجود دارد؛ لغو خودکار انجام نشد.");

        var assignments = await _db.TeacherAssignments
            .Where(x => x.PrimaryClassroomAssignmentGroupId == group.Id &&
                        x.AcademicYearId == academicYearId &&
                        x.ClassSectionId == classSectionId && x.IsActive)
            .ToListAsync(cancellationToken);
        if (assignments.Count == 0 ||
            assignments.Any(x => x.TeacherId != group.TeacherId))
            throw new InvalidOperationException(
                "گروه ابتدایی با ردیف‌های تخصیص آن سازگار نیست؛ لغو انجام نشد.");

        group.Deactivate();
        await _db.SaveChangesAsync(cancellationToken);
        foreach (var assignment in assignments)
            assignment.Deactivate();

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
        }
        catch (Exception ex) when (IsSqliteAssignmentConflict(ex))
        {
            throw new InvalidOperationException(
                "لغو گروه با یک تغییر همزمان برخورد کرد؛ فهرست را تازه‌سازی و دوباره تلاش کنید.", ex);
        }
    }

    public async Task<bool> DeactivateAssignmentAsync(
        Guid schoolId,
        Guid academicYearId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await (
            from a in _db.TeacherAssignments
            join year in _db.AcademicYears
                on a.AcademicYearId equals year.Id
            where a.Id == assignmentId &&
                  a.AcademicYearId == academicYearId &&
                  year.SchoolId == schoolId
            select a)
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment == null)
            return false;

        var gradeNumber = await (
            from section in _db.ClassSections
            join grade in _db.Grades on section.GradeId equals grade.Id
            where section.Id == assignment.ClassSectionId
            select grade.GradeNumber)
            .FirstAsync(cancellationToken);

        if (gradeNumber <= 3)
            throw new InvalidOperationException(
                "لغو انفرادی مضمون در صنف‌های اول تا سوم مجاز نیست؛ تمام تخصیص‌های این شعبه باید یک‌جا لغو شوند.");

        assignment.Deactivate();

        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureTeacherExistsAsync(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.Teachers.AnyAsync(
            x => x.Id == teacherId && x.SchoolId == schoolId,
            cancellationToken);

        if (!exists)
            throw new KeyNotFoundException("استاد در این مکتب پیدا نشد.");
    }

    private async Task EnsureCurriculumMatchesAcademicYearAsync(
        Guid curriculumPlanId,
        string academicYearName,
        CancellationToken cancellationToken)
    {
        var curriculum = await _db.CurriculumPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == curriculumPlanId,
                cancellationToken);

        if (curriculum is null || !curriculum.IsActive || !curriculum.IsApproved)
            throw new InvalidOperationException(
                "نصاب درسی باید موجود، فعال و تأییدشده باشد.");

        if (!string.Equals(
                curriculum.EffectiveFromAcademicYear.Trim(),
                academicYearName.Trim(),
                StringComparison.Ordinal))
            throw new InvalidOperationException(
                "سال مؤثر نصاب درسی با سال تعلیمی انتخاب‌شده مطابقت ندارد.");
    }

    private static bool IsSqliteAssignmentConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite &&
                (sqlite.SqliteErrorCode is 5 or 6 or 19))
                return true;
        }
        return false;
    }

    private static TeacherSubjectSpecialtyResponse ToSpecialtyResponse(
        TeacherSubjectSpecialty specialty,
        Subject subject)
    {
        return new TeacherSubjectSpecialtyResponse(
            specialty.Id,
            specialty.TeacherId,
            specialty.SubjectId,
            subject.Code,
            subject.Name,
            specialty.IsActive);
    }
}
