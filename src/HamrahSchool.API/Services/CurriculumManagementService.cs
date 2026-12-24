using System.Data;
using HamrahSchool.API.Contracts.Subjects;
using HamrahSchool.Core.Entities;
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
        CancellationToken cancellationToken)
    {
        return await _db.CurriculumPlans
            .AsNoTracking()
            .OrderByDescending(c => c.EffectiveFromAcademicYear)
            .Select(c => new CurriculumPlanResponse(
                c.Id,
                c.Name,
                c.EffectiveFromAcademicYear,
                c.IsActive,
                c.IsApproved,
                c.CreatedAtUtc,
                _db.GradeSubjects.Count(gs => gs.CurriculumPlanId == c.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<CurriculumPlanResponse> CreateCurriculumAsync(
        string name,
        string effectiveFromAcademicYear,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نصاب درسی الزامی است.");

        if (string.IsNullOrWhiteSpace(effectiveFromAcademicYear))
            throw new ArgumentException("سال تعلیمی الزامی است.");

        var year = effectiveFromAcademicYear.Trim();

        if (await _db.CurriculumPlans.AnyAsync(
                c => c.EffectiveFromAcademicYear == year,
                cancellationToken))
            throw new InvalidOperationException(
                "برای این سال تعلیمی قبلاً نصاب درسی ایجاد شده است.");

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

        var curriculum = new CurriculumPlan(name, year);
        curriculum.MakeDraft();

        _db.CurriculumPlans.Add(curriculum);
        await _db.SaveChangesAsync(cancellationToken);

        // نسخه جدید از نصاب فعال و تأییدشده کاپی می‌شود.
        var sourceCurriculum = await _db.CurriculumPlans
            .AsNoTracking()
            .Where(c => c.IsActive && c.IsApproved)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (sourceCurriculum is not null)
        {
            var entries = await _db.GradeSubjects
                .AsNoTracking()
                .Where(gs => gs.CurriculumPlanId == sourceCurriculum.Id)
                .ToListAsync(cancellationToken);

            foreach (var entry in entries)
            {
                var copy = new GradeSubject(
                    curriculum.Id,
                    entry.SubjectId,
                    entry.GradeNumber,
                    entry.WeeklyHours);

                if (!entry.IsActive)
                    copy.Deactivate();

                _db.GradeSubjects.Add(copy);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        var count = await _db.GradeSubjects.CountAsync(
            gs => gs.CurriculumPlanId == curriculum.Id,
            cancellationToken);

        return new CurriculumPlanResponse(
            curriculum.Id,
            curriculum.Name,
            curriculum.EffectiveFromAcademicYear,
            curriculum.IsActive,
            curriculum.IsApproved,
            curriculum.CreatedAtUtc,
            count);
    }

    public async Task CreateDraftForAcademicYearAsync(
        string academicYearName,
        CancellationToken cancellationToken)
    {
        var year = academicYearName.Trim();

        if (await _db.CurriculumPlans.AnyAsync(
                c => c.EffectiveFromAcademicYear == year,
                cancellationToken))
            throw new InvalidOperationException(
                "برای این سال تعلیمی قبلاً نصاب درسی ایجاد شده است.");

        var source = await _db.CurriculumPlans
            .Where(c => c.IsActive && c.IsApproved)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var draft = new CurriculumPlan(
            $"نصاب درسی سال {year}", year);
        draft.MakeDraft();

        _db.CurriculumPlans.Add(draft);

        if (source is not null)
        {
            var entries = await _db.GradeSubjects
                .AsNoTracking()
                .Where(gs => gs.CurriculumPlanId == source.Id)
                .ToListAsync(cancellationToken);

            foreach (var entry in entries)
            {
                var copy = new GradeSubject(
                    draft.Id,
                    entry.SubjectId,
                    entry.GradeNumber,
                    entry.WeeklyHours);

                if (!entry.IsActive)
                    copy.Deactivate();

                _db.GradeSubjects.Add(copy);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateCurriculumAsync(
        Guid curriculumId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

        var curriculum = await _db.CurriculumPlans.FirstOrDefaultAsync(
            c => c.Id == curriculumId, cancellationToken);

        if (curriculum is null)
            throw new KeyNotFoundException("نصاب درسی موردنظر پیدا نشد.");

        // برای فعال‌سازی، هر ۱۲ صنف باید مضمون فعال داشته باشند.
        var gradeTotals = await _db.GradeSubjects
            .Where(gs => gs.CurriculumPlanId == curriculumId && gs.IsActive)
            .GroupBy(gs => gs.GradeNumber)
            .Select(group => new
            {
                GradeNumber = group.Key,
                TotalHours = group.Sum(gs => gs.WeeklyHours)
            })
            .ToListAsync(cancellationToken);

        var availableGrades = gradeTotals
            .Select(g => g.GradeNumber)
            .ToHashSet();

        var missingGrades = Enumerable.Range(1, 12)
            .Where(grade => !availableGrades.Contains(grade))
            .ToList();

        if (missingGrades.Count > 0)
            throw new InvalidOperationException(
                $"برای صنف‌های {string.Join("، ", missingGrades)} مضمون فعال ثبت نشده است.");

        // ظرفیت هفتگی بر اساس شش روز درسی:
        // صنف‌های ۱ تا ۳: ۲۴ ساعت؛ صنف‌های ۴ تا ۶: ۳۰ ساعت؛ صنف‌های ۷ تا ۱۲: ۳۶ ساعت.
        var invalidGrades = gradeTotals
            .Where(g => g.TotalHours != GetExpectedWeeklyHours(g.GradeNumber))
            .ToList();

        if (invalidGrades.Count > 0)
        {
            var details = string.Join(
                "، ",
                invalidGrades.Select(g =>
                    $"صنف {g.GradeNumber}: {g.TotalHours} ساعت (مورد انتظار: {GetExpectedWeeklyHours(g.GradeNumber)} ساعت)"));

            throw new InvalidOperationException(
                $"مجموع ساعات هفتگی نصاب با ظرفیت درسی صنف‌ها مطابقت ندارد: {details}.");
        }

        var previouslyApprovedPlanExists = await _db.CurriculumPlans
            .AnyAsync(c => c.EffectiveFromAcademicYear == curriculum.EffectiveFromAcademicYear &&
                           c.IsApproved && c.Id != curriculumId,
                cancellationToken);

        if (previouslyApprovedPlanExists)
            throw new InvalidOperationException(
                "برای این سال تعلیمی قبلاً یک نصاب تأیید شده است؛ تأیید نصاب جایگزین از مسیر عادی مجاز نیست.");

        // تأیید و فعال‌سازی هم‌زمان انجام می‌شود.
        curriculum.ApproveAndActivate();

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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

    public async Task<GradeSubjectResponse> SetGradeSubjectAsync(
        Guid curriculumId,
        int gradeNumber,
        Guid subjectId,
        int weeklyHours,
        CancellationToken cancellationToken)
    {
        if (gradeNumber < 1 || gradeNumber > 12)
            throw new ArgumentOutOfRangeException(
                nameof(gradeNumber), "شماره صنف باید بین ۱ تا ۱۲ باشد.");

        if (weeklyHours < 1 || weeklyHours > 40)
            throw new ArgumentOutOfRangeException(
                nameof(weeklyHours), "ساعات هفتگی باید بین ۱ تا ۴۰ باشد.");

        var curriculum = await _db.CurriculumPlans.FirstOrDefaultAsync(
            c => c.Id == curriculumId, cancellationToken);

        if (curriculum is null)
            throw new KeyNotFoundException("نصاب درسی موردنظر پیدا نشد.");

        curriculum.EnsureEditable();

        var subject = await _db.Subjects.FirstOrDefaultAsync(
            s => s.Id == subjectId, cancellationToken);

        if (subject is null || !subject.IsActive)
            throw new KeyNotFoundException("مضمون فعال موردنظر پیدا نشد.");

        var entry = await _db.GradeSubjects.FirstOrDefaultAsync(
            gs => gs.CurriculumPlanId == curriculumId
                  && gs.GradeNumber == gradeNumber
                  && gs.SubjectId == subjectId,
            cancellationToken);

        if (entry is null)
        {
            entry = new GradeSubject(
                curriculumId, subjectId, gradeNumber, weeklyHours);

            _db.GradeSubjects.Add(entry);
        }
        else
        {
            entry.ChangeWeeklyHours(weeklyHours);
            entry.Activate();
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new GradeSubjectResponse(
            entry.Id,
            entry.CurriculumPlanId,
            entry.SubjectId,
            subject.Code,
            subject.Name,
            entry.GradeNumber,
            entry.WeeklyHours,
            entry.IsActive);
    }

    public async Task DeactivateGradeSubjectAsync(
        Guid curriculumId,
        int gradeNumber,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var curriculum = await _db.CurriculumPlans.FirstOrDefaultAsync(
            c => c.Id == curriculumId, cancellationToken);

        if (curriculum is null)
            throw new KeyNotFoundException("نصاب درسی موردنظر پیدا نشد.");

        curriculum.EnsureEditable();

        var entry = await _db.GradeSubjects.FirstOrDefaultAsync(
            gs => gs.CurriculumPlanId == curriculumId
                  && gs.GradeNumber == gradeNumber
                  && gs.SubjectId == subjectId,
            cancellationToken);

        if (entry is null)
            throw new KeyNotFoundException(
                "مضمون موردنظر در این صنف ثبت نشده است.");

        entry.Deactivate();
        await _db.SaveChangesAsync(cancellationToken);
    }
}
