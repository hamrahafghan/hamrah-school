using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HamrahSchool.Tests;

public sealed class CurriculumPlanGuardTriggerTests
{
    [Fact]
    public void ClassSectionAndLineageTriggers_RejectMismatchedRelationships()
    {
        using var connection = CreateDatabaseWithGuards();
        var schoolId = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var otherYearId = Guid.NewGuid();
        var planId = Guid.NewGuid();

        InsertYear(connection, yearId, schoolId);
        InsertYear(connection, otherYearId, schoolId);
        InsertPlan(connection, planId, schoolId, yearId, 1, 0);

        Execute(connection, $"""
            INSERT INTO "ClassSections" ("Id", "AcademicYearId", "CurriculumPlanId")
            VALUES ('{Guid.NewGuid()}', '{yearId}', '{planId}');
            """);

        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            INSERT INTO "ClassSections" ("Id", "AcademicYearId", "CurriculumPlanId")
            VALUES ('{Guid.NewGuid()}', '{otherYearId}', '{planId}');
            """));

        Assert.Throws<SqliteException>(() => InsertPlan(
            connection,
            Guid.NewGuid(),
            schoolId,
            yearId,
            3,
            0,
            previousPlanId: Guid.NewGuid()));
    }

    [Fact]
    public void PlanAndGradeSubjectTriggers_ProtectTerminalPlans()
    {
        using var connection = CreateDatabaseWithGuards();
        var schoolId = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var approvedPlanId = Guid.NewGuid();
        InsertYear(connection, yearId, schoolId);
        InsertPlan(connection, approvedPlanId, schoolId, yearId, 1, 2);

        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            INSERT INTO "GradeSubjects" ("Id", "CurriculumPlanId", "WeeklyHours")
            VALUES ('{Guid.NewGuid()}', '{approvedPlanId}', 5);
            """));

        var successorId = Guid.NewGuid();
        InsertPlan(
            connection,
            successorId,
            schoolId,
            yearId,
            2,
            0,
            previousPlanId: approvedPlanId);
        Execute(connection, $"""
            UPDATE "CurriculumPlans"
            SET "Status" = 4,
                "SupersededByPlanId" = '{successorId}',
                "SupersededAtUtc" = '2026-12-27T00:00:00Z'
            WHERE "Id" = '{approvedPlanId}';
            """);

        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            UPDATE "CurriculumPlans"
            SET "Name" = 'changed'
            WHERE "Id" = '{approvedPlanId}';
            """));
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            DELETE FROM "CurriculumPlans" WHERE "Id" = '{approvedPlanId}';
            """));
    }

    [Fact]
    public void GradeSubjectClosedYearAndAuditTriggers_RejectProtectedChanges()
    {
        using var connection = CreateDatabaseWithGuards();
        var schoolId = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        InsertYear(connection, yearId, schoolId);
        InsertPlan(connection, planId, schoolId, yearId, 1, 0);

        var gradeSubjectId = Guid.NewGuid();
        Execute(connection, $"""
            INSERT INTO "GradeSubjects" ("Id", "CurriculumPlanId", "WeeklyHours")
            VALUES ('{gradeSubjectId}', '{planId}', 5);
            """);
        var auditId = Guid.NewGuid();
        Execute(connection, $"""
            INSERT INTO "CurriculumPlanAuditEvents"
                ("Id", "PlanId", "SchoolId", "AcademicYearId", "VersionNumber", "ToStatus")
            VALUES ('{auditId}', '{planId}', '{schoolId}', '{yearId}', 1, 0);
            """);

        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            UPDATE "CurriculumPlanAuditEvents"
            SET "ToStatus" = 1 WHERE "Id" = '{auditId}';
            """));
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            DELETE FROM "CurriculumPlanAuditEvents" WHERE "Id" = '{auditId}';
            """));

        Execute(connection, $"""
            UPDATE "AcademicYears" SET "Status" = 3 WHERE "Id" = '{yearId}';
            """);
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            UPDATE "AcademicYears" SET "Status" = 2 WHERE "Id" = '{yearId}';
            """));
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            DELETE FROM "AcademicYears" WHERE "Id" = '{yearId}';
            """));
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            UPDATE "GradeSubjects" SET "WeeklyHours" = 6
            WHERE "Id" = '{gradeSubjectId}';
            """));
        Assert.Throws<SqliteException>(() => Execute(connection, $"""
            DELETE FROM "GradeSubjects" WHERE "Id" = '{gradeSubjectId}';
            """));
    }

    private static SqliteConnection CreateDatabaseWithGuards()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Execute(connection, """
            CREATE TABLE "AcademicYears" (
                "Id" TEXT PRIMARY KEY,
                "SchoolId" TEXT NOT NULL,
                "Status" INTEGER NOT NULL
            );
            CREATE TABLE "CurriculumPlans" (
                "Id" TEXT PRIMARY KEY,
                "SchoolId" TEXT,
                "AcademicYearId" TEXT,
                "VersionNumber" INTEGER,
                "Status" INTEGER NOT NULL,
                "PreviousVersionPlanId" TEXT,
                "CopiedFromPlanId" TEXT,
                "SupersededByPlanId" TEXT,
                "Name" TEXT NOT NULL,
                "EffectiveFromAcademicYear" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "SubmittedAtUtc" TEXT,
                "ApprovedAtUtc" TEXT,
                "RejectedAtUtc" TEXT,
                "SupersededAtUtc" TEXT,
                "IsActive" INTEGER NOT NULL,
                "IsApproved" INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE "ClassSections" (
                "Id" TEXT PRIMARY KEY,
                "AcademicYearId" TEXT NOT NULL,
                "CurriculumPlanId" TEXT
            );
            CREATE TABLE "GradeSubjects" (
                "Id" TEXT PRIMARY KEY,
                "CurriculumPlanId" TEXT NOT NULL,
                "WeeklyHours" INTEGER NOT NULL
            );
            CREATE TABLE "CurriculumPlanAuditEvents" (
                "Id" TEXT PRIMARY KEY,
                "PlanId" TEXT NOT NULL,
                "SchoolId" TEXT NOT NULL,
                "AcademicYearId" TEXT NOT NULL,
                "VersionNumber" INTEGER NOT NULL,
                "ToStatus" INTEGER NOT NULL
            );
            """);
        Execute(connection, ExtractTriggerSql());
        return connection;
    }

    private static string ExtractTriggerSql()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var db = new SchoolDbContext(options);
        var script = db.Database.GetService<IMigrator>().GenerateScript(
            "20261227020446_ConstrainCurriculumPlanIntegrity",
            "20261227020530_ProtectCurriculumPlanIntegrity");
        var start = script.IndexOf("CREATE TRIGGER", StringComparison.Ordinal);
        var end = script.IndexOf(
            "INSERT INTO \"__EFMigrationsHistory\"",
            start,
            StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "Expected trigger DDL in migration script.");
        return script[start..end];
    }

    private static void InsertYear(
        SqliteConnection connection,
        Guid yearId,
        Guid schoolId,
        int status = 2)
        => Execute(connection, $"""
            INSERT INTO "AcademicYears" ("Id", "SchoolId", "Status")
            VALUES ('{yearId}', '{schoolId}', {status});
            """);

    private static void InsertPlan(
        SqliteConnection connection,
        Guid planId,
        Guid schoolId,
        Guid yearId,
        int versionNumber,
        int status,
        Guid? previousPlanId = null)
        => Execute(connection, $"""
            INSERT INTO "CurriculumPlans" (
                "Id", "SchoolId", "AcademicYearId", "VersionNumber", "Status",
                "PreviousVersionPlanId", "Name", "EffectiveFromAcademicYear",
                "CreatedAtUtc", "SubmittedAtUtc", "ApprovedAtUtc",
                "IsActive", "IsApproved")
            VALUES (
                '{planId}', '{schoolId}', '{yearId}', {versionNumber}, {status},
                {(previousPlanId.HasValue ? $"'{previousPlanId}'" : "NULL")},
                'plan', '2026', '2026-01-01', '2026-01-01',
                {(status == 2 ? "'2026-01-02'" : "NULL")}, 1, 0);
            """);

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
