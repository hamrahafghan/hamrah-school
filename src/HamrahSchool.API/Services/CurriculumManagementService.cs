using HamrahSchool.API.Contracts.Subjects;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class CurriculumManagementService
{
    private readonly SchoolDbContext _db;

    public CurriculumManagementService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SubjectResponse>> GetSubjectsAsync(
        CancellationToken cancellationToken)
    {
        return await _db.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SubjectResponse(
                s.Id, s.Code, s.Name, s.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubjectResponse> CreateSubjectAsync(
        string code,
        string name,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 50)
            throw new ArgumentException(
                "کد مضمون الزامی است و نباید بیشتر از ۵۰ حرف باشد.");

        var normalizedCode = code.Trim();

        if (await _db.Subjects.AnyAsync(
                s => s.Code == normalizedCode,
                cancellationToken))
            throw new InvalidOperationException(
                "این کد مضمون قبلاً ثبت شده است.");

        var subject = new Subject(normalizedCode, name);
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync(cancellationToken);

        return new SubjectResponse(
            subject.Id, subject.Code, subject.Name, subject.IsActive);
    }

    public async Task<SubjectResponse> RenameSubjectAsync(
        Guid subjectId,
        string name,
        CancellationToken cancellationToken)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(
            s => s.Id == subjectId, cancellationToken);

        if (subject is null)
            throw new KeyNotFoundException("مضمون موردنظر پیدا نشد.");

        subject.Rename(name);
        await _db.SaveChangesAsync(cancellationToken);

        return new SubjectResponse(
            subject.Id, subject.Code, subject.Name, subject.IsActive);
    }

    public async Task DeactivateSubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(
            s => s.Id == subjectId, cancellationToken);

        if (subject is null)
            throw new KeyNotFoundException("مضمون موردنظر پیدا نشد.");

        subject.Deactivate();
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CurriculumPlanResponse>> GetCurriculaAsync(
        IReadOnlyCollection<Guid> schoolIds,
        CancellationToken cancellationToken)
    {
        var scopedSchoolIds = schoolIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (scopedSchoolIds.Length == 0)
            return [];

        return await _db.CurriculumPlans
            .AsNoTracking()
            .Where(c =>
                c.SchoolId.HasValue &&
                scopedSchoolIds.Contains(c.SchoolId.Value))
            .OrderByDescending(c => c.EffectiveFromAcademicYear)
            .ThenByDescending(c => c.VersionNumber)
            .Select(c => new CurriculumPlanResponse(
                c.Id,
                c.Name,
                c.EffectiveFromAcademicYear,
                c.Status == CurriculumPlanStatus.Approved,
                c.Status == CurriculumPlanStatus.Approved,
                c.CreatedAtUtc,
                _db.GradeSubjects.Count(gs => gs.CurriculumPlanId == c.Id)))
            .ToListAsync(cancellationToken);
    }

    private static int GetExpectedWeeklyHours(int gradeNumber)
    {
        if (gradeNumber < 1 || gradeNumber > 12)
            throw new ArgumentOutOfRangeException(nameof(gradeNumber));

        return gradeNumber <= 3 ? 24
            : gradeNumber <= 6 ? 30
            : 36;
    }

    public async Task<IReadOnlyList<GradeCurriculumSummaryResponse>>
        GetCurriculumSummaryAsync(
            Guid curriculumId,
            CancellationToken cancellationToken)
    {
        if (!await _db.CurriculumPlans.AnyAsync(
                c => c.Id == curriculumId, cancellationToken))
            throw new KeyNotFoundException("نصاب درسی موردنظر پیدا نشد.");

        var entries = await _db.GradeSubjects
            .AsNoTracking()
            .Where(gs => gs.CurriculumPlanId == curriculumId)
            .ToListAsync(cancellationToken);

        var result = new List<GradeCurriculumSummaryResponse>();

        for (var grade = 1; grade <= 12; grade++)
        {
            var gradeEntries = entries
                .Where(gs => gs.GradeNumber == grade)
                .ToList();

            var activeEntries = gradeEntries
                .Where(gs => gs.IsActive)
                .ToList();

            var totalHours = activeEntries.Sum(gs => gs.WeeklyHours);
            int? expectedHours = GetExpectedWeeklyHours(grade);

            string? warning = null;

            if (activeEntries.Count == 0)
            {
                warning = "برای این صنف هیچ مضمون فعالی ثبت نشده است.";
            }
            else if (expectedHours.HasValue && totalHours != expectedHours.Value)
            {
                warning = $"مجموع ساعات باید {expectedHours.Value} ساعت باشد؛ مقدار فعلی {totalHours} ساعت است.";
            }

            result.Add(new GradeCurriculumSummaryResponse(
                grade,
                activeEntries.Count,
                gradeEntries.Count - activeEntries.Count,
                totalHours,
                expectedHours,
                warning is null,
                warning));
        }

        return result;
    }

    public async Task<IReadOnlyList<GradeSubjectResponse>> GetGradeSubjectsAsync(
        Guid curriculumId,
        int gradeNumber,
        CancellationToken cancellationToken)
    {
        if (gradeNumber < 1 || gradeNumber > 12)
            throw new ArgumentOutOfRangeException(
                nameof(gradeNumber), "شماره صنف باید بین ۱ تا ۱۲ باشد.");

        if (!await _db.CurriculumPlans.AnyAsync(
                c => c.Id == curriculumId, cancellationToken))
            throw new KeyNotFoundException("نصاب درسی موردنظر پیدا نشد.");

        return await (
            from gs in _db.GradeSubjects.AsNoTracking()
            join subject in _db.Subjects.AsNoTracking()
                on gs.SubjectId equals subject.Id
            where gs.CurriculumPlanId == curriculumId
                  && gs.GradeNumber == gradeNumber
            orderby subject.Name
            select new GradeSubjectResponse(
                gs.Id,
                gs.CurriculumPlanId,
                gs.SubjectId,
                subject.Code,
                subject.Name,
                gs.GradeNumber,
                gs.WeeklyHours,
                gs.IsActive)
        ).ToListAsync(cancellationToken);
    }

}
