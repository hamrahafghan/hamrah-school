using HamrahSchool.API.Services;
using HamrahSchool.API.Contracts.TeacherTeaching;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HamrahSchool.Tests;

public sealed class PrimaryClassroomAssignmentMigrationTests
{
    private const string CompositeForeignKeyMigration =
        "20261223191726_EnforcePrimaryClassroomGroupSectionYearForeignKey";
    private const string DatabaseGuardMigration =
        "20261223192751_AddPrimaryClassroomAssignmentDatabaseGuards";
    private const string PreviousMigration = DatabaseGuardMigration;
    private const string ColumnMigration =
        "20261223195325_AddCurriculumApprovalAndGradeSubjectActivation";
    private const string ApprovedCurriculumMigration =
        "20261224033730_EnforceSingleApprovedCurriculumPerYear";

    [Fact]
    public async Task ApprovedCurriculumMigration_SucceedsWithoutConflict_AndPreservesRows()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        var migrator = db.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(ColumnMigration);

        var planId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "CurriculumPlans"
                ("Id", "Name", "EffectiveFromAcademicYear", "IsActive", "IsApproved", "CreatedAtUtc")
            VALUES ({planId}, 'Approved legacy plan', '۱۴۰۵', 1, 1, '2026-01-01 00:00:00');
            """);

        await migrator.MigrateAsync();

        Assert.Equal(1, await ScalarIntAsync(connection, """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'index'
              AND name = 'IX_CurriculumPlans_EffectiveFromAcademicYear_Approved'
              AND sql LIKE '%UNIQUE%'
              AND sql LIKE '%IsApproved%';
            """));
        Assert.True(await db.CurriculumPlans.AnyAsync(
            x => x.Id == planId && x.IsApproved));
        Assert.Contains(ApprovedCurriculumMigration, await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task ApprovedCurriculumMigration_RejectsConflict_AndRollsBackWithoutChangingRows()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        var migrator = db.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(ColumnMigration);

        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "CurriculumPlans"
                ("Id", "Name", "EffectiveFromAcademicYear", "IsActive", "IsApproved", "CreatedAtUtc")
            VALUES ({firstId}, 'Approved first', '۱۴۰۵', 0, 1, '2026-01-01 00:00:00');
            INSERT INTO "CurriculumPlans"
                ("Id", "Name", "EffectiveFromAcademicYear", "IsActive", "IsApproved", "CreatedAtUtc")
            VALUES ({secondId}, 'Approved second', '۱۴۰۵', 0, 1, '2026-01-02 00:00:00');
            """);

        var error = await Assert.ThrowsAsync<SqliteException>(() => migrator.MigrateAsync());
        Assert.Contains("CHECK constraint failed", error.Message);
        Assert.Equal(2, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM CurriculumPlans WHERE EffectiveFromAcademicYear = '۱۴۰۵' AND IsApproved = 1;"));
        Assert.Equal(0, await ScalarIntAsync(connection, """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'index'
              AND name = 'IX_CurriculumPlans_EffectiveFromAcademicYear_Approved';
            """));
        Assert.DoesNotContain(ApprovedCurriculumMigration, await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task CompositeForeignKeyMigration_RollsBackSchemaAndHistory_WhenLaterCommandFails()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        var migrator = db.Database.GetService<IMigrator>();

        await migrator.MigrateAsync(CompositeForeignKeyMigration);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER "TR_PrimaryGroups_RequireActiveAssignment_Update"
            BEFORE INSERT ON "AcademicYears"
            BEGIN SELECT 1; END;
            """);

        await Assert.ThrowsAsync<SqliteException>(() => migrator.MigrateAsync());

        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(CompositeForeignKeyMigration, applied);
        Assert.DoesNotContain(DatabaseGuardMigration, applied);

        var compositeSectionForeignKey = await ScalarIntAsync(connection, """
            SELECT COUNT(*)
            FROM pragma_foreign_key_list('PrimaryClassroomAssignmentGroups')
            WHERE id = (
                SELECT id FROM pragma_foreign_key_list('PrimaryClassroomAssignmentGroups')
                WHERE "from" = 'ClassSectionId' AND "to" = 'Id' AND seq = 0
            )
              AND "from" IN ('ClassSectionId', 'AcademicYearId');
            """);
        var partiallyCreatedGuard = await ScalarIntAsync(connection, """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'trigger'
              AND name = 'TR_PrimaryGroups_RequireActiveAssignment_Insert';
            """);
        var collisionTriggerRemains = await ScalarIntAsync(connection, """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'trigger'
              AND name = 'TR_PrimaryGroups_RequireActiveAssignment_Update';
            """);

        Assert.Equal(2, compositeSectionForeignKey);
        Assert.Equal(0, partiallyCreatedGuard);
        Assert.Equal(1, collisionTriggerRemains);
    }

    [Fact]
    public async Task SqliteTriggers_AllowAtomicCreationAndBlockEmptyActiveGroup()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();

        var school = new School("مکتب آزمایشی مهاجرت");
        db.Schools.Add(school);
        await db.SaveChangesAsync();

        var year = new AcademicYear(
            school.Id, "۱۴۰۵",
            new DateOnly(2026, 3, 21), new DateOnly(2027, 3, 20));
        var grade = new Grade(1, "صنف اول");
        year.Activate();
        db.AcademicYears.Add(year);
        db.Grades.Add(grade);
        await db.SaveChangesAsync();

        var section = new ClassSection(year.Id, grade.Id, "الف");
        var teacher = new Teacher(
            school.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد", "آزمایشی", "محمد", TeacherGender.Male);
        teacher.SetPrimaryClassroomQualification(true);
        var curriculum = new CurriculumPlan("نصاب آزمایشی", "۱۴۰۵");
        curriculum.ApproveAndActivate();
        var subject = new Subject($"TEST-{Guid.NewGuid():N}", "مضمون");
        db.ClassSections.Add(section);
        db.Teachers.Add(teacher);
        db.CurriculumPlans.Add(curriculum);
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();

        var rejectedGroupId = Guid.NewGuid();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PrimaryClassroomAssignmentGroups"
                ("Id", "AcademicYearId", "ClassSectionId", "TeacherId", "CreatedAtUtc", "IsActive")
            VALUES ({rejectedGroupId}, {year.Id}, {section.Id}, {teacher.Id}, {DateTime.UtcNow}, 1);
            """));

        Assert.False(await db.PrimaryClassroomAssignmentGroups
            .AnyAsync(x => x.Id == rejectedGroupId));

        var gradeSubject = new GradeSubject(curriculum.Id, subject.Id, 1, 24);
        db.GradeSubjects.Add(gradeSubject);
        await db.SaveChangesAsync();
        var service = new TeacherTeachingService(db);

        var assignments = await service.CreatePrimaryClassroomAssignmentsAsync(
            school.Id, teacher.Id,
            new CreatePrimaryClassroomAssignmentsRequest(year.Id, section.Id, curriculum.Id));

        Assert.NotEmpty(assignments);
        var group = await db.PrimaryClassroomAssignmentGroups.SingleAsync(x => x.IsActive);
        Assert.True(await db.TeacherAssignments.AnyAsync(
            x => x.PrimaryClassroomAssignmentGroupId == group.Id && x.IsActive));

        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE TeacherAssignments SET IsActive = 0 WHERE PrimaryClassroomAssignmentGroupId = {group.Id};"));

        Assert.True(await service.DeactivatePrimaryClassroomAssignmentsAsync(
            school.Id, year.Id, section.Id));
        Assert.False((await db.PrimaryClassroomAssignmentGroups
            .SingleAsync(x => x.Id == group.Id)).IsActive);
        Assert.All(await db.TeacherAssignments.ToListAsync(), x => Assert.False(x.IsActive));
    }

    [Fact]
    public async Task ColumnMigration_UpgradesLegacyRowsAndLeavesTeacherTeachingServiceUsable()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        var migrator = db.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);

        var curriculumId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var gradeSubjectId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "CurriculumPlans"
                ("Id", "Name", "EffectiveFromAcademicYear", "IsActive", "CreatedAtUtc")
            VALUES ({curriculumId}, 'Legacy curriculum', '۱۴۰۵', 1, '2026-01-01 00:00:00');
            INSERT INTO "Subjects" ("Id", "Code", "Name", "IsActive")
            VALUES ({subjectId}, 'LEGACY-SUBJECT', 'Legacy subject', 1);
            INSERT INTO "GradeSubjects"
                ("Id", "CurriculumPlanId", "SubjectId", "GradeNumber", "WeeklyHours")
            VALUES ({gradeSubjectId}, {curriculumId}, {subjectId}, 1, 24);
            """);

        await migrator.MigrateAsync();

        var curriculum = await db.CurriculumPlans.SingleAsync(x => x.Id == curriculumId);
        var gradeSubject = await db.GradeSubjects.SingleAsync(x => x.Id == gradeSubjectId);
        Assert.True(curriculum.IsActive);
        Assert.False(curriculum.IsApproved);
        Assert.True(gradeSubject.IsActive);
        Assert.Equal("Legacy curriculum", curriculum.Name);
        Assert.Equal(24, gradeSubject.WeeklyHours);
        Assert.Equal(0, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM pragma_foreign_key_check;"));

        var newCurriculum = new CurriculumPlan("نصاب جدید", "۱۴۰۶");
        var newGradeSubject = new GradeSubject(
            newCurriculum.Id, Guid.NewGuid(), 1, 24);
        Assert.False(newCurriculum.IsApproved);
        Assert.True(newGradeSubject.IsActive);

        var school = new School("مکتب آزمایشی ارتقا");
        var year = new AcademicYear(
            school.Id, "۱۴۰۵",
            new DateOnly(2026, 3, 21), new DateOnly(2027, 3, 20));
        var grade = new Grade(1, "صنف اول");
        var section = new ClassSection(year.Id, grade.Id, "الف");
        var teacher = new Teacher(
            school.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد", "آزمایشی", "محمد", TeacherGender.Male);
        teacher.SetPrimaryClassroomQualification(true);
        db.Schools.Add(school);
        db.AcademicYears.Add(year);
        db.Grades.Add(grade);
        db.ClassSections.Add(section);
        db.Teachers.Add(teacher);
        await db.SaveChangesAsync();

        curriculum.ApproveAndActivate();
        await db.SaveChangesAsync();

        var service = new TeacherTeachingService(db);
        var assignments = await service.CreatePrimaryClassroomAssignmentsAsync(
            school.Id, teacher.Id,
            new CreatePrimaryClassroomAssignmentsRequest(
                year.Id, section.Id, curriculumId));
        Assert.NotEmpty(assignments);
        Assert.True(await db.PrimaryClassroomAssignmentGroups.AnyAsync(
            x => x.ClassSectionId == section.Id && x.IsActive));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM \"CurriculumPlans\";"));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM \"GradeSubjects\";"));

        await migrator.MigrateAsync(PreviousMigration);
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM \"CurriculumPlans\";"));
        Assert.Equal(1, await ScalarIntAsync(connection,
            "SELECT COUNT(*) FROM \"GradeSubjects\";"));
        Assert.Equal(0, await ScalarIntAsync(connection, """
            SELECT COUNT(*) FROM pragma_table_info('CurriculumPlans') WHERE name = 'IsApproved';
            """));
        Assert.Equal(0, await ScalarIntAsync(connection, """
            SELECT COUNT(*) FROM pragma_table_info('GradeSubjects') WHERE name = 'IsActive';
            """));
    }

    private static SqliteConnection CreateConnection()
        => new($"Data Source=PrimaryMigration-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");

    private static SchoolDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(connection)
            .Options;
        return new SchoolDbContext(options);
    }

    private static async Task<int> ScalarIntAsync(
        SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
