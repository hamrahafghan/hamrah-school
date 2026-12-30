using System.Data;
using System.Text.Json;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.Services;
using HamrahSchool.Core.ValueObjects;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Infrastructure.Services;

public sealed class CurriculumPlanManagementService
    : ICurriculumPlanManagementService
{
    private readonly SchoolDbContext _db;

    public CurriculumPlanManagementService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CurriculumPlan>> GetPlansAsync(
        IReadOnlyCollection<Guid> schoolIds,
        Guid? academicYearId,
        CancellationToken cancellationToken)
    {
        var scopedSchoolIds = schoolIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (scopedSchoolIds.Length == 0)
            return [];

        var query = _db.CurriculumPlans
            .AsNoTracking()
            .Where(plan =>
                plan.SchoolId.HasValue &&
                scopedSchoolIds.Contains(plan.SchoolId.Value));

        if (academicYearId.HasValue)
            query = query.Where(plan => plan.AcademicYearId == academicYearId);

        return await query
            .OrderBy(plan => plan.EffectiveFromAcademicYear)
            .ThenBy(plan => plan.VersionNumber)
            .ToListAsync(cancellationToken);
    }

    public Task<CurriculumPlan?> GetPlanAsync(
        Guid planId,
        CancellationToken cancellationToken)
        => _db.CurriculumPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(plan => plan.Id == planId, cancellationToken);

    public async Task<IReadOnlyList<CurriculumPlan>> GetVersionHistoryAsync(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var plan = await _db.CurriculumPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == planId, cancellationToken);

        if (plan?.SchoolId is not Guid schoolId ||
            plan.AcademicYearId is not Guid academicYearId)
        {
            throw new KeyNotFoundException("نسخه نصاب موردنظر پیدا نشد.");
        }

        return await _db.CurriculumPlans
            .AsNoTracking()
            .Where(candidate =>
                candidate.SchoolId == schoolId &&
                candidate.AcademicYearId == academicYearId)
            .OrderBy(candidate => candidate.VersionNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CurriculumPlanAuditEvent>> GetAuditEventsAsync(
        Guid planId,
        CancellationToken cancellationToken)
    {
        if (!await _db.CurriculumPlans.AnyAsync(
                plan => plan.Id == planId,
                cancellationToken))
        {
            throw new KeyNotFoundException("نصاب موردنظر پیدا نشد.");
        }

        return await _db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .Where(audit => audit.PlanId == planId)
            .OrderBy(audit => audit.OccurredAtUtc)
            .ThenBy(audit => audit.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CurriculumPlanGradeSubject>>
        GetGradeSubjectsAsync(
            Guid planId,
            int? gradeNumber,
            CancellationToken cancellationToken)
    {
        if (!await _db.CurriculumPlans.AnyAsync(
                plan => plan.Id == planId,
                cancellationToken))
        {
            throw new KeyNotFoundException("نصاب موردنظر پیدا نشد.");
        }

        var query =
            from gradeSubject in _db.GradeSubjects.AsNoTracking()
            join subject in _db.Subjects.AsNoTracking()
                on gradeSubject.SubjectId equals subject.Id
            where gradeSubject.CurriculumPlanId == planId
            select new
            {
                gradeSubject.Id,
                gradeSubject.CurriculumPlanId,
                gradeSubject.SubjectId,
                SubjectCode = subject.Code,
                SubjectName = subject.Name,
                gradeSubject.GradeNumber,
                gradeSubject.WeeklyHours,
                gradeSubject.IsActive
            };

        if (gradeNumber.HasValue)
            query = query.Where(item => item.GradeNumber == gradeNumber.Value);

        var entries = await query
            .OrderBy(item => item.GradeNumber)
            .ThenBy(item => item.SubjectName)
            .ThenBy(item => item.SubjectId)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        return entries
            .Select(item => new CurriculumPlanGradeSubject(
                item.Id,
                item.CurriculumPlanId,
                item.SubjectId,
                item.SubjectCode,
                item.SubjectName,
                item.GradeNumber,
                item.WeeklyHours,
                item.IsActive))
            .ToList();
    }

    public Task<CurriculumPlan> CreateDraftAsync(
        Guid schoolId,
        Guid academicYearId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var year = await GetAcademicYearAsync(
                academicYearId, schoolId, cancellationToken);

            var latestVersion = await GetLatestVersionAsync(
                schoolId, academicYearId, cancellationToken);

            if (latestVersion.HasValue)
                throw new InvalidOperationException(
                    "برای این مکتب و سال قبلاً Plan ثبت شده است؛ نسخه اصلاحی یا کپی صریح ایجاد کنید.");

            var plan = new CurriculumPlan(schoolId, year, 1, name);
            _db.CurriculumPlans.Add(plan);
            _db.CurriculumPlanAuditEvents.Add(plan.CreateAuditEvent(context));
            await _db.SaveChangesAsync(cancellationToken);
            return plan;
        }, cancellationToken);

    public Task<CurriculumPlan> CreateRevisionAsync(
        Guid sourcePlanId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var source = await GetPlanTrackedAsync(sourcePlanId, cancellationToken);
            var schoolId = RequireSchoolId(source);
            var academicYearId = RequireAcademicYearId(source);
            var year = await GetAcademicYearAsync(
                academicYearId, schoolId, cancellationToken);

            if (source.Status is not (
                    CurriculumPlanStatus.Approved or
                    CurriculumPlanStatus.Rejected))
            {
                throw new InvalidOperationException(
                    "نسخه اصلاحی فقط از Plan تأییدشده یا ردشده ساخته می‌شود.");
            }

            var latestVersion = await GetLatestVersionAsync(
                schoolId, academicYearId, cancellationToken);
            if (latestVersion != source.VersionNumber)
                throw new InvalidOperationException(
                    "نسخه انتخاب‌شده آخرین نسخه این سال نیست؛ برای حفظ lineage از نسخه دیگری استفاده کنید.");

            var revision = new CurriculumPlan(
                schoolId,
                year,
                checked(source.VersionNumber!.Value + 1),
                name,
                previousVersionPlan: source);

            await CopyGradeSubjectsAsync(source.Id, revision.Id, cancellationToken);
            _db.CurriculumPlans.Add(revision);
            _db.CurriculumPlanAuditEvents.Add(revision.CreateAuditEvent(
                context,
                JsonSerializer.Serialize(new
                {
                    operation = "revision",
                    sourcePlanId = source.Id
                })));
            await _db.SaveChangesAsync(cancellationToken);
            return revision;
        }, cancellationToken);

    public Task<CurriculumPlan> CopyToAcademicYearAsync(
        Guid sourcePlanId,
        Guid targetAcademicYearId,
        string? name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var source = await GetPlanTrackedAsync(sourcePlanId, cancellationToken);
            var schoolId = RequireSchoolId(source);
            var sourceYearId = RequireAcademicYearId(source);

            if (source.Status != CurriculumPlanStatus.Approved)
                throw new InvalidOperationException(
                    "فقط Plan تأییدشده را می‌توان به سال جدید کپی کرد.");

            var sourceYear = await GetAcademicYearAsync(
                sourceYearId, schoolId, cancellationToken);
            var targetYear = await GetAcademicYearAsync(
                targetAcademicYearId, schoolId, cancellationToken);

            if (targetYear.StartDate <= sourceYear.StartDate)
                throw new InvalidOperationException(
                    "سال مقصد باید بعد از سال منبع باشد.");

            var immediatePreviousYear = await _db.AcademicYears
                .Where(year =>
                    year.SchoolId == schoolId &&
                    year.StartDate < targetYear.StartDate)
                .OrderByDescending(year => year.StartDate)
                .ThenBy(year => year.Id)
                .Select(year => (Guid?)year.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (immediatePreviousYear != sourceYearId)
                throw new InvalidOperationException(
                    "Plan منبع به سال تعلیمی بلافاصله قبل از سال مقصد تعلق ندارد.");

            if (await _db.CurriculumPlans.AnyAsync(plan =>
                    plan.SchoolId == schoolId &&
                    plan.AcademicYearId == targetYear.Id,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "سال مقصد قبلاً دارای Plan است؛ کپی خودکار یا نسخه تکراری مجاز نیست.");
            }

            var copy = new CurriculumPlan(
                schoolId,
                targetYear,
                1,
                string.IsNullOrWhiteSpace(name)
                    ? $"نصاب درسی سال {targetYear.Name}"
                    : name,
                copiedFromPlan: source);

            await CopyGradeSubjectsAsync(source.Id, copy.Id, cancellationToken);
            _db.CurriculumPlans.Add(copy);
            _db.CurriculumPlanAuditEvents.Add(copy.CreateAuditEvent(
                context,
                JsonSerializer.Serialize(new
                {
                    operation = "copy",
                    sourcePlanId = source.Id
                })));
            await _db.SaveChangesAsync(cancellationToken);
            return copy;
        }, cancellationToken);

    public Task<CurriculumPlan> UpdateDraftAsync(
        Guid planId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var year = await GetAcademicYearAsync(
                RequireAcademicYearId(plan),
                RequireSchoolId(plan),
                cancellationToken);

            var audit = plan.ChangeName(name, year, context);
            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.Add(audit);
            await _db.SaveChangesAsync(cancellationToken);
            return plan;
        }, cancellationToken);

    public Task<CurriculumPlanGradeSubject> SetGradeSubjectAsync(
        Guid planId,
        int gradeNumber,
        Guid subjectId,
        int weeklyHours,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            if (gradeNumber is < 1 or > 12)
                throw new ArgumentOutOfRangeException(
                    nameof(gradeNumber), "شماره صنف باید بین ۱ تا ۱۲ باشد.");

            if (weeklyHours is < 1 or > 40)
                throw new ArgumentOutOfRangeException(
                    nameof(weeklyHours), "ساعات هفتگی باید بین ۱ تا ۴۰ باشد.");

            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var year = await GetAcademicYearAsync(
                RequireAcademicYearId(plan),
                RequireSchoolId(plan),
                cancellationToken);
            plan.EnsureGradeSubjectsEditable(year);

            var subject = await _db.Subjects.FirstOrDefaultAsync(
                candidate => candidate.Id == subjectId && candidate.IsActive,
                cancellationToken);
            if (subject is null)
                throw new KeyNotFoundException("مضمون فعال موردنظر پیدا نشد.");

            var entry = await _db.GradeSubjects.FirstOrDefaultAsync(
                candidate =>
                    candidate.CurriculumPlanId == planId &&
                    candidate.GradeNumber == gradeNumber &&
                    candidate.SubjectId == subjectId,
                cancellationToken);

            var oldHours = entry?.WeeklyHours;
            var wasActive = entry?.IsActive;
            var isNewEntry = entry is null;
            if (entry is null)
            {
                entry = new GradeSubject(planId, subjectId, gradeNumber, weeklyHours);
                _db.GradeSubjects.Add(entry);
            }
            else
            {
                entry.ChangeWeeklyHours(weeklyHours);
                entry.Activate();
            }

            var audit = plan.RecordContentChange(
                year,
                context,
                JsonSerializer.Serialize(new
                {
                    operation = isNewEntry ? "add" : "set",
                    gradeSubjectId = entry.Id,
                    subjectId,
                    gradeNumber,
                    beforeWeeklyHours = oldHours,
                    afterWeeklyHours = weeklyHours,
                    beforeIsActive = wasActive,
                    afterIsActive = entry.IsActive
                }));

            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.Add(audit);
            await _db.SaveChangesAsync(cancellationToken);

            return new CurriculumPlanGradeSubject(
                entry.Id,
                entry.CurriculumPlanId,
                entry.SubjectId,
                subject.Code,
                subject.Name,
                entry.GradeNumber,
                entry.WeeklyHours,
                entry.IsActive);
        }, cancellationToken);

    public Task DeleteGradeSubjectAsync(
        Guid planId,
        Guid gradeSubjectId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var year = await GetAcademicYearAsync(
                RequireAcademicYearId(plan),
                RequireSchoolId(plan),
                cancellationToken);
            plan.EnsureGradeSubjectsEditable(year);

            var entry = await _db.GradeSubjects.FirstOrDefaultAsync(
                candidate =>
                    candidate.Id == gradeSubjectId &&
                    candidate.CurriculumPlanId == planId,
                cancellationToken);
            if (entry is null)
                throw new KeyNotFoundException(
                    "مضمون موردنظر در این Plan پیدا نشد.");

            var audit = plan.RecordContentChange(
                year,
                context,
                JsonSerializer.Serialize(new
                {
                    operation = "delete",
                    gradeSubjectId = entry.Id,
                    entry.SubjectId,
                    entry.GradeNumber,
                    entry.WeeklyHours,
                    entry.IsActive
                }));

            _db.GradeSubjects.Remove(entry);
            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.Add(audit);
            await _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task SubmitAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var year = await GetAcademicYearAsync(
                RequireAcademicYearId(plan),
                RequireSchoolId(plan),
                cancellationToken);
            var audit = plan.Submit(year, context);

            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.Add(audit);
            await _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task ApproveAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var schoolId = RequireSchoolId(plan);
            var academicYearId = RequireAcademicYearId(plan);
            var year = await GetAcademicYearAsync(
                academicYearId, schoolId, cancellationToken);

            var currentlyApproved = await _db.CurriculumPlans
                .FirstOrDefaultAsync(candidate =>
                        candidate.SchoolId == schoolId &&
                        candidate.AcademicYearId == academicYearId &&
                        candidate.Status == CurriculumPlanStatus.Approved,
                    cancellationToken);

            var auditEvents = new List<CurriculumPlanAuditEvent>(2);
            if (currentlyApproved is not null)
            {
                auditEvents.Add(currentlyApproved.SupersedeBy(plan, context));
                await _db.SaveChangesAsync(cancellationToken);
            }

            auditEvents.AddRange(plan.Approve(year, null, context));
            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.AddRange(auditEvents);
            await _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task RejectAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken)
        => InTransactionAsync(async () =>
        {
            var plan = await GetPlanTrackedAsync(planId, cancellationToken);
            var year = await GetAcademicYearAsync(
                RequireAcademicYearId(plan),
                RequireSchoolId(plan),
                cancellationToken);
            var audit = plan.Reject(year, context);

            await _db.SaveChangesAsync(cancellationToken);
            _db.CurriculumPlanAuditEvents.Add(audit);
            await _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    private async Task<AcademicYear> GetAcademicYearAsync(
        Guid academicYearId,
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        var year = await _db.AcademicYears.FirstOrDefaultAsync(
            candidate =>
                candidate.Id == academicYearId &&
                candidate.SchoolId == schoolId,
            cancellationToken);
        return year ?? throw new KeyNotFoundException(
            "سال تعلیمی در این مکتب پیدا نشد.");
    }

    private async Task<CurriculumPlan> GetPlanTrackedAsync(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var plan = await _db.CurriculumPlans.FirstOrDefaultAsync(
            candidate => candidate.Id == planId,
            cancellationToken);
        return plan ?? throw new KeyNotFoundException("نصاب موردنظر پیدا نشد.");
    }

    private async Task<int?> GetLatestVersionAsync(
        Guid schoolId,
        Guid academicYearId,
        CancellationToken cancellationToken)
        => await _db.CurriculumPlans
            .Where(plan =>
                plan.SchoolId == schoolId &&
                plan.AcademicYearId == academicYearId)
            .MaxAsync(plan => plan.VersionNumber, cancellationToken);

    private async Task CopyGradeSubjectsAsync(
        Guid sourcePlanId,
        Guid targetPlanId,
        CancellationToken cancellationToken)
    {
        var sourceEntries = await _db.GradeSubjects
            .AsNoTracking()
            .Where(entry => entry.CurriculumPlanId == sourcePlanId)
            .ToListAsync(cancellationToken);

        foreach (var source in sourceEntries)
        {
            var copy = new GradeSubject(
                targetPlanId,
                source.SubjectId,
                source.GradeNumber,
                source.WeeklyHours);
            if (!source.IsActive)
                copy.Deactivate();
            _db.GradeSubjects.Add(copy);
        }
    }

    private static Guid RequireSchoolId(CurriculumPlan plan)
        => plan.SchoolId ?? throw new InvalidOperationException(
            "Plan قدیمی بدون مکتب به گردش‌کار جدید قابل انتساب نیست.");

    private static Guid RequireAcademicYearId(CurriculumPlan plan)
        => plan.AcademicYearId ?? throw new InvalidOperationException(
            "Plan قدیمی بدون سال تعلیمی به گردش‌کار جدید قابل انتساب نیست.");

    private async Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task InTransactionAsync(
        Func<Task> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await operation();
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _db.ChangeTracker.Clear();
            throw;
        }
    }
}
