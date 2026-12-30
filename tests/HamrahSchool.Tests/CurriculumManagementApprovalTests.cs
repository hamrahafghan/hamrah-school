using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class CurriculumManagementApprovalTests
{
    [Fact]
    public async Task ApprovalWorkflow_RevisesApprovedPlanAndAllowsIndependentAcademicYear()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var school = new School("مکتب آزمایشی تأیید نصاب");
        var firstYear = CreateYear(school.Id, "۱۴۰۵", 2026, active: true);
        var nextYear = CreateYear(school.Id, "۱۴۰۶", 2027);
        var subject = new Subject("CURR-TEST", "مضمون آزمایشی");
        db.AddRange(school, firstYear, nextYear, subject);
        await db.SaveChangesAsync();

        var service = new CurriculumPlanManagementService(db);
        var principalId = Guid.NewGuid();
        var first = await service.CreateDraftAsync(
            school.Id,
            firstYear.Id,
            "نصاب سال نخست",
            Context(principalId, "ایجاد پیش‌نویس"),
            default);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateDraftAsync(
                school.Id,
                firstYear.Id,
                "پیش‌نویس مستقل دیگر",
                Context(principalId, "تلاش برای تکرار"),
                default));

        await service.SetGradeSubjectAsync(
            first.Id, 1, subject.Id, 5, Context(principalId, "افزودن مضمون"), default);
        await service.SubmitAsync(
            first.Id, Context(principalId, "ارسال برای بررسی"), default);
        await service.ApproveAsync(
            first.Id, Context(Guid.NewGuid(), "تأیید نسخه نخست"), default);

        var revision = await service.CreateRevisionAsync(
            first.Id,
            "نصاب اصلاحی",
            Context(principalId, "ایجاد نسخه اصلاحی"),
            default);
        await service.SetGradeSubjectAsync(
            revision.Id, 1, subject.Id, 6, Context(principalId, "اصلاح ساعات"), default);
        await service.SubmitAsync(
            revision.Id, Context(principalId, "ارسال نسخه اصلاحی"), default);
        await service.ApproveAsync(
            revision.Id, Context(Guid.NewGuid(), "تأیید نسخه اصلاحی"), default);

        var nextYearPlan = await service.CreateDraftAsync(
            school.Id,
            nextYear.Id,
            "نصاب مستقل سال بعد",
            Context(principalId, "ایجاد برای سال بعد"),
            default);
        var versions = await service.GetVersionHistoryAsync(revision.Id, default);
        Assert.Equal(2, versions.Count);
        Assert.Equal(1, versions.Count(plan =>
            plan.Status == CurriculumPlanStatus.Approved));
        Assert.Equal(CurriculumPlanStatus.Superseded,
            versions.Single(plan => plan.Id == first.Id).Status);
        Assert.Equal(CurriculumPlanStatus.Approved,
            versions.Single(plan => plan.Id == revision.Id).Status);
        Assert.Equal(CurriculumPlanStatus.Draft,
            (await service.GetPlanAsync(nextYearPlan.Id, default))!.Status);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SetGradeSubjectAsync(
                revision.Id,
                1,
                subject.Id,
                5,
                Context(principalId, "ویرایش نسخه تأییدشده"),
                default));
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
        => new(actorId, DateTime.UtcNow, reason, Guid.NewGuid());

    private static SqliteConnection OpenConnection(string? databaseName = null)
    {
        var connection = new SqliteConnection(
            $"Data Source={databaseName ?? $"CurriculumApproval-{Guid.NewGuid():N}"};Mode=Memory;Cache=Shared");
        connection.Open();
        return connection;
    }

    private static SchoolDbContext CreateContext(SqliteConnection connection)
        => new(new DbContextOptionsBuilder<SchoolDbContext>().UseSqlite(connection).Options);
}
