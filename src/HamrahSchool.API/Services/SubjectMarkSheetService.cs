using System.Data;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public class SubjectMarkSheetService
{
    private readonly SchoolDbContext _db;

    public SubjectMarkSheetService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<SubjectMarkSheet> CreateAsync(
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        Guid teacherId,
        MarkSheetPeriod period,
        int writtenMax,
        int oralMax,
        int classActivityMax,
        int homeworkMax,
        CancellationToken cancellationToken = default)
    {
        if (academicYearId == Guid.Empty ||
            classSectionId == Guid.Empty ||
            gradeSubjectId == Guid.Empty ||
            teacherId == Guid.Empty)
        {
            throw new ArgumentException("اطلاعات شقه کامل نیست.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var academicYear = await _db.AcademicYears
            .FirstOrDefaultAsync(
                y => y.Id == academicYearId,
                cancellationToken);

        if (academicYear == null)
            throw new KeyNotFoundException("سال تعلیمی پیدا نشد.");

        if (academicYear.Status != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "ایجاد شقه فقط در سال تعلیمی فعال مجاز است.");

        var classSection = await _db.ClassSections
            .FirstOrDefaultAsync(
                s => s.Id == classSectionId &&
                     s.AcademicYearId == academicYearId,
                cancellationToken);

        if (classSection == null)
            throw new KeyNotFoundException(
                "شعبه موردنظر در این سال تعلیمی پیدا نشد.");

        if (!classSection.IsActive)
            throw new InvalidOperationException(
                "برای شعبه غیرفعال نمی‌توان شقه ایجاد کرد.");

        var grade = await _db.Grades
            .FirstOrDefaultAsync(
                g => g.Id == classSection.GradeId,
                cancellationToken);

        if (grade == null)
            throw new InvalidOperationException(
                "صنف مربوط به این شعبه پیدا نشد.");

        var gradeSubject = await _db.GradeSubjects
            .FirstOrDefaultAsync(
                gs => gs.Id == gradeSubjectId,
                cancellationToken);

        if (gradeSubject == null)
            throw new KeyNotFoundException(
                "مضمون موردنظر در نصاب درسی پیدا نشد.");

        if (gradeSubject.GradeNumber != grade.GradeNumber)
            throw new InvalidOperationException(
                "این مضمون مربوط به شماره صنف انتخاب‌شده نیست.");

        if (!gradeSubject.IsActive)
            throw new InvalidOperationException(
                "مضمون انتخاب‌شده در نصاب غیرفعال است.");

        var curriculumPlan = await _db.CurriculumPlans
            .FirstOrDefaultAsync(
                cp => cp.Id == gradeSubject.CurriculumPlanId,
                cancellationToken);

        if (curriculumPlan == null ||
            curriculumPlan.SchoolId != academicYear.SchoolId ||
            curriculumPlan.AcademicYearId != academicYear.Id ||
            curriculumPlan.Status != CurriculumPlanStatus.Approved)
            throw new InvalidOperationException(
                "نصاب تأییدشده و مؤثر برای این سال تعلیمی پیدا نشد.");

        var subjectIsActive = await _db.Subjects
            .AnyAsync(
                subject => subject.Id == gradeSubject.SubjectId &&
                           subject.IsActive,
                cancellationToken);

        if (!subjectIsActive)
            throw new InvalidOperationException("مضمون انتخاب‌شده فعال نیست.");

        var teacher = await _db.Teachers
            .FirstOrDefaultAsync(
                t => t.Id == teacherId,
                cancellationToken);

        if (teacher == null)
            throw new KeyNotFoundException("استاد پیدا نشد.");

        if (teacher.SchoolId != academicYear.SchoolId)
            throw new InvalidOperationException(
                "استاد متعلق به مکتب این سال تعلیمی نیست.");

        if (!teacher.IsActive)
            throw new InvalidOperationException(
                "استاد انتخاب‌شده غیرفعال است.");

        var duplicateExists = await _db.SubjectMarkSheets
            .AnyAsync(
                m => m.AcademicYearId == academicYearId &&
                     m.ClassSectionId == classSectionId &&
                     m.GradeSubjectId == gradeSubjectId &&
                     m.Period == period,
                cancellationToken);

        if (duplicateExists)
            throw new InvalidOperationException(
                "برای این مضمون، شعبه و دوره قبلاً شقه ایجاد شده است.");

        var markSheet = new SubjectMarkSheet(
            academicYearId,
            classSectionId,
            gradeSubjectId,
            teacherId,
            period,
            writtenMax,
            oralMax,
            classActivityMax,
            homeworkMax);

        var enrollmentIds = await (
            from enrollment in _db.StudentEnrollments
            join record in _db.StudentSchoolRecords
                on enrollment.StudentSchoolRecordId equals record.Id
            where enrollment.AcademicYearId == academicYearId
                  && enrollment.ClassSectionId == classSectionId
                  && enrollment.Status == EnrollmentStatus.Active
                  && record.SchoolId == academicYear.SchoolId
                  && record.Status == StudentSchoolRecordStatus.Active
            select enrollment.Id
        ).ToListAsync(cancellationToken);

        var entries = enrollmentIds
            .Select(enrollmentId =>
                new SubjectMarkSheetEntry(markSheet, enrollmentId))
            .ToList();

        _db.SubjectMarkSheets.Add(markSheet);
        _db.SubjectMarkSheetEntries.AddRange(entries);

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return markSheet;
    }

    public async Task<SubjectMarkSheetEntry> UpdateEntryMarksAsync(
        Guid markSheetId,
        Guid entryId,
        int writtenMark,
        int oralMark,
        int classActivityMark,
        int homeworkMark,
        CancellationToken cancellationToken = default)
    {
        if (markSheetId == Guid.Empty || entryId == Guid.Empty)
            throw new ArgumentException("شناسه شقه یا ردیف معتبر نیست.");

        var markSheet = await _db.SubjectMarkSheets
            .FirstOrDefaultAsync(
                m => m.Id == markSheetId,
                cancellationToken);

        if (markSheet == null)
            throw new KeyNotFoundException("شقه نمرات پیدا نشد.");

        var entry = await _db.SubjectMarkSheetEntries
            .FirstOrDefaultAsync(
                e => e.Id == entryId &&
                     e.SubjectMarkSheetId == markSheetId,
                cancellationToken);

        if (entry == null)
            throw new KeyNotFoundException(
                "ردیف شاگرد در این شقه پیدا نشد.");

        entry.UpdateMarks(
            markSheet,
            writtenMark,
            oralMark,
            classActivityMark,
            homeworkMark);

        await _db.SaveChangesAsync(cancellationToken);

        return entry;
    }

    public async Task<SubjectMarkSheet?> GetByIdAsync(
        Guid markSheetId,
        CancellationToken cancellationToken = default)
    {
        return await _db.SubjectMarkSheets
            .AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.Id == markSheetId,
                cancellationToken);
    }

    public async Task<List<SubjectMarkSheetEntry>> GetEntriesAsync(
        Guid markSheetId,
        CancellationToken cancellationToken = default)
    {
        var markSheetExists = await _db.SubjectMarkSheets
            .AnyAsync(
                m => m.Id == markSheetId,
                cancellationToken);

        if (!markSheetExists)
            throw new KeyNotFoundException("شقه نمرات پیدا نشد.");

        return await _db.SubjectMarkSheetEntries
            .AsNoTracking()
            .Where(e => e.SubjectMarkSheetId == markSheetId)
            .OrderBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }
}
