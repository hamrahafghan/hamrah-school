using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class CurriculumPlanManagementServiceTests
{
    [Fact]
    public async Task PlanLifecycle_CopiesContentAndAtomicallySupersedesApprovedVersion()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var school = new School("مکتب آزمایشی مدیریت نصاب");
        var year = CreateYear(school.Id, "۱۴۰۵", 2026, active: true);
        var nextYear = CreateYear(school.Id, "۱۴۰۶", 2027);
        var subject = new Subject("PLAN-A", "مضمون الف");
        var removedSubject = new Subject("PLAN-B", "مضمون ب");
        db.AddRange(school, year, nextYear, subject, removedSubject);
        await db.SaveChangesAsync();

        var service = new CurriculumPlanManagementService(db);
        var schoolPrincipal = Guid.NewGuid();
        var createContext = Context(schoolPrincipal, "ایجاد پیش‌نویس");
        var first = await service.CreateDraftAsync(
            school.Id, year.Id, "نصاب پایه", createContext, default);

        var added = await service.SetGradeSubjectAsync(
            first.Id, 1, subject.Id, 5, Context(schoolPrincipal, "افزودن مضمون"), default);
        Assert.Equal(5, added.WeeklyHours);

        var edited = await service.SetGradeSubjectAsync(
            first.Id, 1, subject.Id, 6, Context(schoolPrincipal, "ویرایش ساعات"), default);
        Assert.Equal(added.Id, edited.Id);
        Assert.Equal(6, edited.WeeklyHours);

        var removed = await service.SetGradeSubjectAsync(
            first.Id, 2, removedSubject.Id, 2, Context(schoolPrincipal, "افزودن مضمون دوم"), default);
        await service.DeleteGradeSubjectAsync(
            first.Id,
            removed.Id,
            Context(schoolPrincipal, "حذف مضمون دوم"),
            default);

        await service.UpdateDraftAsync(
            first.Id, "نصاب پایه اصلاح‌شده", Context(schoolPrincipal, "تغییر نام"), default);
        await service.SubmitAsync(
            first.Id, Context(schoolPrincipal, "ارسال نسخه نخست"), default);
        await service.ApproveAsync(
            first.Id, Context(Guid.NewGuid(), "تأیید نسخه نخست"), default);

        var revision = await service.CreateRevisionAsync(
            first.Id,
            "نصاب اصلاحی",
            Context(schoolPrincipal, "ایجاد نسخه اصلاحی"),
            default);
        Assert.Equal(2, revision.VersionNumber);
        Assert.Equal(first.Id, revision.PreviousVersionPlanId);
        var copiedSubjects = await service.GetGradeSubjectsAsync(
            revision.Id, null, default);
        Assert.Single(copiedSubjects);
        Assert.Equal(6, copiedSubjects[0].WeeklyHours);

        var approvalContext = Context(Guid.NewGuid(), "تأیید نسخه اصلاحی");
        await service.SubmitAsync(revision.Id, Context(schoolPrincipal, "ارسال نسخه اصلاحی"), default);
        await service.ApproveAsync(revision.Id, approvalContext, default);

        var approvedPlans = await db.CurriculumPlans
            .AsNoTracking()
            .Where(plan =>
                plan.SchoolId == school.Id &&
                plan.AcademicYearId == year.Id &&
                plan.Status == CurriculumPlanStatus.Approved)
            .ToListAsync();
        Assert.Equal(revision.Id, Assert.Single(approvedPlans).Id);

        var previousVersion = await db.CurriculumPlans
            .AsNoTracking()
            .SingleAsync(plan => plan.Id == first.Id);
        Assert.Equal(CurriculumPlanStatus.Superseded, previousVersion.Status);
        Assert.Equal(revision.Id, previousVersion.SupersededByPlanId);

        var approvalEvents = await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .Where(audit =>
                audit.CorrelationId == approvalContext.CorrelationId &&
                (audit.PlanId == first.Id || audit.PlanId == revision.Id))
            .ToListAsync();
        Assert.Equal(2, approvalEvents.Count);
        Assert.Contains(approvalEvents, audit =>
            audit.PlanId == first.Id &&
            audit.EventType == CurriculumPlanAuditEventType.Superseded);
        Assert.Contains(approvalEvents, audit =>
            audit.PlanId == revision.Id &&
            audit.EventType == CurriculumPlanAuditEventType.Approved);
        Assert.All(approvalEvents, audit =>
            Assert.Equal(approvalContext.CorrelationId, audit.CorrelationId));

        var copy = await service.CopyToAcademicYearAsync(
            revision.Id,
            nextYear.Id,
            "نصاب سال بعد",
            Context(schoolPrincipal, "کپی سال قبل"),
            default);
        Assert.Equal(CurriculumPlanStatus.Draft, copy.Status);
        Assert.Equal(revision.Id, copy.CopiedFromPlanId);
        Assert.Null(copy.PreviousVersionPlanId);
        Assert.Single(await service.GetGradeSubjectsAsync(copy.Id, null, default));
        Assert.Equal(2, (await service.GetVersionHistoryAsync(revision.Id, default)).Count);
        Assert.NotEmpty(await service.GetAuditEventsAsync(revision.Id, default));
    }

    [Fact]
    public async Task RejectedVersion_CannotBeEditedAndNextVersionNumberIsNotReused()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var school = new School("مکتب آزمایشی نسخه‌ها");
        var year = CreateYear(school.Id, "۱۴۰۵", 2026, active: true);
        db.AddRange(school, year);
        await db.SaveChangesAsync();

        var service = new CurriculumPlanManagementService(db);
        var principalId = Guid.NewGuid();
        var rejected = await service.CreateDraftAsync(
            school.Id, year.Id, "نسخه ردشده", Context(principalId, "ایجاد"), default);
        await service.SubmitAsync(
            rejected.Id, Context(principalId, "ارسال"), default);
        var rejectionContext = Context(Guid.NewGuid(), "پوشش درسی کامل نیست");
        await service.RejectAsync(rejected.Id, rejectionContext, default);

        Assert.Equal("پوشش درسی کامل نیست",
            (await service.GetAuditEventsAsync(rejected.Id, default))
            .Single(audit => audit.EventType == CurriculumPlanAuditEventType.Rejected)
            .Reason);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateDraftAsync(
                rejected.Id, "ویرایش ممنوع", Context(principalId, "تلاش ویرایش"), default));

        var revision = await service.CreateRevisionAsync(
            rejected.Id,
            "نسخه دوم",
            Context(principalId, "اصلاح نسخه ردشده"),
            default);
        Assert.Equal(2, revision.VersionNumber);
        Assert.Equal(rejected.Id, revision.PreviousVersionPlanId);
    }

    [Fact]
    public async Task ApprovalFailure_RollsBackBothPlanStatusesAndAuditEvents()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var school = new School("مکتب آزمایشی تراکنش");
        var year = CreateYear(school.Id, "۱۴۰۵", 2026, active: true);
        db.AddRange(school, year);
        await db.SaveChangesAsync();

        var service = new CurriculumPlanManagementService(db);
        var principalId = Guid.NewGuid();
        var first = await service.CreateDraftAsync(
            school.Id, year.Id, "نسخه نخست", Context(principalId, "ایجاد"), default);
        await service.SubmitAsync(first.Id, Context(principalId, "ارسال"), default);
        await service.ApproveAsync(first.Id, Context(Guid.NewGuid(), "تأیید"), default);
        var revision = await service.CreateRevisionAsync(
            first.Id, "نسخه اصلاحی", Context(principalId, "اصلاح"), default);
        await service.SubmitAsync(
            revision.Id, Context(principalId, "ارسال اصلاحی"), default);

        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER FailCurriculumPlanApprovalAudit
            BEFORE INSERT ON "CurriculumPlanAuditEvents"
            WHEN NEW."EventType" IN (4, 6)
            BEGIN
                SELECT RAISE(ABORT, 'Injected audit failure');
            END;
            """);

        var approvalContext = Context(Guid.NewGuid(), "تأیید ناموفق");
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            service.ApproveAsync(revision.Id, approvalContext, default));

        var plans = await db.CurriculumPlans
            .AsNoTracking()
            .Where(plan => plan.Id == first.Id || plan.Id == revision.Id)
            .ToDictionaryAsync(plan => plan.Id);
        Assert.Equal(CurriculumPlanStatus.Approved, plans[first.Id].Status);
        Assert.Equal(CurriculumPlanStatus.Submitted, plans[revision.Id].Status);
        Assert.Null(plans[first.Id].SupersededByPlanId);
        Assert.Empty(await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .Where(audit => audit.CorrelationId == approvalContext.CorrelationId)
            .ToListAsync());
    }

    private static AcademicYear CreateYear(
        Guid schoolId,
        string name,
        int startYear,
        bool active = false)
    {
        var year = new AcademicYear(
            schoolId,
            name,
            new DateOnly(startYear, 3, 21),
            new DateOnly(startYear + 1, 3, 20));
        if (active)
            year.Activate();
        return year;
    }

    private static CurriculumPlanTransitionContext Context(
        Guid actorId,
        string reason)
        => new(
            actorId,
            DateTime.UtcNow,
            reason,
            Guid.NewGuid());

    private static SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(
            $"Data Source=CurriculumPlanService-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        connection.Open();
        return connection;
    }

    private static SchoolDbContext CreateContext(SqliteConnection connection)
        => new(new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(connection)
            .Options);
}
