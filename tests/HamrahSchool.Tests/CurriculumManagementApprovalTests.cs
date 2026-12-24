using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace HamrahSchool.Tests;

public sealed class CurriculumManagementApprovalTests
{
    [Fact]
    public async Task ConcurrentApprovalRequests_ApproveExactlyOnePlanPerYear()
    {
        var databaseName = $"CurriculumRace-{Guid.NewGuid():N}";
        await using var keeperConnection = OpenConnection(databaseName);
        await using (var seedDb = CreateContext(OpenConnection(databaseName)))
        {
            await seedDb.Database.EnsureCreatedAsync();
            var first = await SeedCompleteDraftAsync(seedDb, "۱۴۰۵", "همزمان الف");
            var second = await SeedCompleteDraftAsync(seedDb, "۱۴۰۵", "همزمان ب");
            var otherYear = await SeedCompleteDraftAsync(seedDb, "۱۴۰۶", "سال مستقل");
            var otherYearService = new CurriculumManagementService(seedDb);
            await otherYearService.ActivateCurriculumAsync(otherYear.Id, default);

            var firstId = first.Id;
            var secondId = second.Id;
            var otherYearId = otherYear.Id;
            var startGate = new Barrier(2);

            async Task<Exception?> ActivateAsync(Guid id)
            {
                await using var connection = OpenConnection(databaseName);
                await using var db = CreateContext(connection);
                var service = new CurriculumManagementService(db);
                return await Task.Run(async () =>
                {
                    startGate.SignalAndWait();
                    try
                    {
                        await service.ActivateCurriculumAsync(id, default);
                        return null;
                    }
                    catch (Exception exception)
                    {
                        return exception;
                    }
                });
            }

            var timer = Stopwatch.StartNew();
            var results = await Task.WhenAll(ActivateAsync(firstId), ActivateAsync(secondId));
            timer.Stop();

            Assert.Equal(1, results.Count(x => x is null));
            Assert.Equal(1, results.Count(x => x is not null));
            Assert.All(results.Where(x => x is not null), exception =>
                Assert.True(exception is InvalidOperationException or SqliteException));

            await using var verifyConnection = OpenConnection(databaseName);
            await using var verifyDb = CreateContext(verifyConnection);
            Assert.Equal(1, await verifyDb.CurriculumPlans.CountAsync(
                x => x.EffectiveFromAcademicYear == "۱۴۰۵" && x.IsApproved));
            Assert.True(await verifyDb.CurriculumPlans.AnyAsync(
                x => x.Id == otherYearId && x.IsApproved && x.IsActive));
            Assert.True(timer.Elapsed >= TimeSpan.Zero);
        }
    }

    [Fact]
    public async Task Approval_IsOnePerYearAcrossLifetime_AndIndependentAcrossYears()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var service = new CurriculumManagementService(db);
        var first = await SeedCompleteDraftAsync(db, "۱۴۰۵", "اول");
        var second = await SeedCompleteDraftAsync(db, "۱۴۰۵", "دوم");
        var nextYear = await SeedCompleteDraftAsync(db, "۱۴۰۶", "سال بعد");

        await service.ActivateCurriculumAsync(first.Id, default);
        Assert.True((await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id)).IsApproved);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ActivateCurriculumAsync(second.Id, default));
        Assert.True((await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id)).IsApproved);

        var approvedFirst = await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id);
        approvedFirst.Deactivate();
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ActivateCurriculumAsync(second.Id, default));
        Assert.False((await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id)).IsActive);

        await service.ActivateCurriculumAsync(nextYear.Id, default);
        Assert.True((await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id)).IsApproved);
        Assert.False((await db.CurriculumPlans.SingleAsync(x => x.Id == first.Id)).IsActive);
        Assert.True((await db.CurriculumPlans.SingleAsync(x => x.Id == nextYear.Id)).IsApproved);
    }

    [Fact]
    public async Task DraftsRemainEditable_AndApprovedCurriculumIsLocked()
    {
        await using var connection = OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var service = new CurriculumManagementService(db);
        var first = new CurriculumPlan("پیش‌نویس اول", "۱۴۰۵");
        var second = new CurriculumPlan("پیش‌نویس دوم", "۱۴۰۵");
        var subject = new Subject("CURR-TEST", "مضمون آزمایشی");
        db.AddRange(first, second, subject);
        await db.SaveChangesAsync();

        await service.SetGradeSubjectAsync(first.Id, 1, subject.Id, 5, default);
        await service.SetGradeSubjectAsync(second.Id, 1, subject.Id, 6, default);
        Assert.Equal(2, await db.CurriculumPlans.CountAsync(x => x.EffectiveFromAcademicYear == "۱۴۰۵"));

        var complete = await SeedCompleteDraftAsync(db, "۱۴۰۶", "تأییدشده");
        await service.ActivateCurriculumAsync(complete.Id, default);
        var subjectId = await db.Subjects.Select(x => x.Id).FirstAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SetGradeSubjectAsync(complete.Id, 1, subjectId, 5, default));
    }

    private static async Task<CurriculumPlan> SeedCompleteDraftAsync(
        SchoolDbContext db, string year, string suffix)
    {
        var plan = new CurriculumPlan($"نصاب {suffix}", year);
        var subjects = Enumerable.Range(1, 12)
            .Select(i => new Subject($"{Guid.NewGuid():N}"[..20], $"مضمون {suffix} {i}"))
            .ToList();
        db.CurriculumPlans.Add(plan);
        db.Subjects.AddRange(subjects);
        await db.SaveChangesAsync();

        for (var grade = 1; grade <= 12; grade++)
        {
            var hours = grade <= 3 ? 24 : grade <= 6 ? 30 : 36;
            db.GradeSubjects.Add(new GradeSubject(
                plan.Id, subjects[grade - 1].Id, grade, hours));
        }
        await db.SaveChangesAsync();
        return plan;
    }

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
