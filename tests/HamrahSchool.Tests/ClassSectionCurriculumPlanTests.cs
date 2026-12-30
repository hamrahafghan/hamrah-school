using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HamrahSchool.Tests;

public sealed class ClassSectionCurriculumPlanTests
{
    [Fact]
    public void AssignCurriculumPlan_ShouldRequireMatchingSchoolAndAcademicYear()
    {
        var schoolId = Guid.NewGuid();
        var academicYear = CreateAcademicYear(schoolId, "۱۴۰۵");
        var section = new ClassSection(
            academicYear.Id,
            Guid.NewGuid(),
            "A");
        var plan = new CurriculumPlan(
            schoolId,
            academicYear,
            1,
            "نصاب سال");

        section.AssignCurriculumPlan(plan, academicYear);

        Assert.Equal(plan.Id, section.CurriculumPlanId);
        Assert.Equal(CurriculumPlanStatus.Draft, plan.Status);
    }

    [Fact]
    public void AssignCurriculumPlan_ShouldRejectMismatchedSchoolOrYear()
    {
        var schoolId = Guid.NewGuid();
        var academicYear = CreateAcademicYear(schoolId, "۱۴۰۵");
        var section = new ClassSection(
            academicYear.Id,
            Guid.NewGuid(),
            "A");
        var otherYear = CreateAcademicYear(schoolId, "۱۴۰۶");
        var otherSchoolYear = CreateAcademicYear(Guid.NewGuid(), "۱۴۰۵");
        var otherYearPlan = new CurriculumPlan(
            schoolId,
            otherYear,
            1,
            "نصاب سال بعد");
        var otherSchoolPlan = new CurriculumPlan(
            otherSchoolYear.SchoolId,
            otherSchoolYear,
            1,
            "نصاب مکتب دیگر");

        Assert.Throws<ArgumentException>(() =>
            section.AssignCurriculumPlan(otherYearPlan, academicYear));
        Assert.Throws<ArgumentException>(() =>
            section.AssignCurriculumPlan(otherSchoolPlan, academicYear));

        Assert.Null(section.CurriculumPlanId);
    }

    [Fact]
    public void Model_MapsOptionalPlanForeignKeyWithRestrictDelete()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var db = new SchoolDbContext(options);

        var section = db.Model.FindEntityType(typeof(ClassSection))!;
        Assert.True(
            section.FindProperty(nameof(ClassSection.CurriculumPlanId))!.IsNullable);

        var foreignKey = Assert.Single(
            section.GetForeignKeys(),
            key => key.PrincipalEntityType.ClrType == typeof(CurriculumPlan) &&
                key.Properties.Select(property => property.Name)
                    .SequenceEqual(new[] { nameof(ClassSection.CurriculumPlanId) }));

        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void MigrationScript_BackfillsOnlyUniqueApprovedPlansWithMatchingScope()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var db = new SchoolDbContext(options);

        var script = db.Database.GetService<IMigrator>().GenerateScript(
            "20261226165027_ExpandCurriculumPlanVersioning",
            "20261227012725_BindClassSectionsToCurriculumPlan");

        Assert.Contains("UPDATE \"ClassSections\" AS section", script);
        Assert.Contains("plan.\"Status\" = 2", script);
        Assert.Contains("candidate.\"SchoolId\" = year.\"SchoolId\"", script);
        Assert.Contains("candidate.\"AcademicYearId\" = section.\"AcademicYearId\"", script);
        Assert.Contains("COUNT(*)", script);
        Assert.Contains("TR_ClassSections_CurriculumPlanScope_Insert", script);
        Assert.DoesNotContain("CreatedAtUtc", script);
        Assert.DoesNotContain("UPDATE \"CurriculumPlans\"", script);
        Assert.DoesNotContain("GradeSubjects", script);
        Assert.DoesNotContain("DROP TABLE", script);
    }

    [Fact]
    public void ConstraintMigrationScript_PreservesLegacyColumnsAndAddsGuards()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var db = new SchoolDbContext(options);

        var script = db.Database.GetService<IMigrator>().GenerateScript(
            "20261227012725_BindClassSectionsToCurriculumPlan",
            "20261227020530_ProtectCurriculumPlanIntegrity");

        Assert.Contains("CK_CurriculumPlans_Status", script);
        Assert.Contains("CK_GradeSubjects_WeeklyHours", script);
        Assert.Contains("CK_AcademicYears_Status", script);
        Assert.Contains("UX_CurriculumPlans_School_Year_Version", script);
        Assert.Contains("UX_CurriculumPlans_OneApprovedPerSchoolYear", script);
        Assert.Contains("\"IsActive\" INTEGER NOT NULL", script);
        Assert.Contains("\"IsApproved\" INTEGER NOT NULL DEFAULT 0", script);
        Assert.Contains("\"IsActive\", \"IsApproved\"", script);
        Assert.Contains(
            "SELECT \"Id\", \"AcademicYearId\", \"ApprovedAtUtc\"",
            script);
        Assert.Contains("FROM \"CurriculumPlans\"", script);
        Assert.Contains("FROM \"GradeSubjects\"", script);
        Assert.Contains("FROM \"CurriculumPlanAuditEvents\"", script);
        Assert.Contains("TR_GradeSubjects_RequireEditablePlan_Update", script);
        Assert.Contains("TR_CurriculumPlans_ProtectTerminal_Update", script);
        Assert.Contains("TR_AcademicYears_ProtectClosed_Update", script);
        Assert.Contains("TR_CurriculumPlanAuditEvents_Immutable_Delete", script);
        Assert.DoesNotContain("UPDATE \"CurriculumPlans\" SET \"Status\" = 2", script);
        Assert.DoesNotContain("DELETE FROM \"GradeSubjects\"", script);

        var downScript = db.Database.GetService<IMigrator>().GenerateScript(
            "20261227020530_ProtectCurriculumPlanIntegrity",
            "20261227012725_BindClassSectionsToCurriculumPlan");
        Assert.Contains("\"IsActive\" INTEGER NOT NULL", downScript);
        Assert.Contains("\"IsApproved\" INTEGER NOT NULL DEFAULT 0", downScript);
        Assert.Contains("\"IsActive\", \"IsApproved\"", downScript);
    }

    private static AcademicYear CreateAcademicYear(Guid schoolId, string name)
        => new(
            schoolId,
            name,
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
}
