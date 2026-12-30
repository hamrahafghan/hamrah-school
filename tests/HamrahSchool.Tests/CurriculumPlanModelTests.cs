using HamrahSchool.Core.Entities;
using HamrahSchool.Core.ValueObjects;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HamrahSchool.Tests;

public sealed class CurriculumPlanModelTests
{
    [Fact]
    public void Model_MapsCanonicalStatusScopedIndexesAndRestrictiveRelationships()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var db = new SchoolDbContext(options);
        var model = db.GetService<IDesignTimeModel>().Model;

        var plan = model.FindEntityType(typeof(CurriculumPlan))!;
        Assert.NotNull(plan.FindProperty(nameof(CurriculumPlan.Status)));
        Assert.Null(plan.FindProperty(nameof(CurriculumPlan.IsActive)));
        Assert.Null(plan.FindProperty(nameof(CurriculumPlan.IsApproved)));

        var versionIndex = Assert.Single(
            plan.GetIndexes(),
            index => index.GetDatabaseName()
                == "UX_CurriculumPlans_School_Year_Version");
        Assert.True(versionIndex.IsUnique);
        Assert.Equal(
            new[]
            {
                nameof(CurriculumPlan.SchoolId),
                nameof(CurriculumPlan.AcademicYearId),
                nameof(CurriculumPlan.VersionNumber)
            },
            versionIndex.Properties.Select(property => property.Name));

        var approvedIndex = Assert.Single(
            plan.GetIndexes(),
            index => index.GetDatabaseName()
                == "UX_CurriculumPlans_OneApprovedPerSchoolYear");
        Assert.True(approvedIndex.IsUnique);
        Assert.Contains("\"Status\" = 2", approvedIndex.GetFilter()!);
        Assert.Contains(
            plan.GetCheckConstraints(),
            constraint => constraint.Name == "CK_CurriculumPlans_Status");
        Assert.Contains(
            plan.GetCheckConstraints(),
            constraint => constraint.Name == "CK_CurriculumPlans_ScopeVersion");

        AssertRestrictiveForeignKey(
            plan,
            typeof(School),
            nameof(CurriculumPlan.SchoolId));
        var academicYearForeignKey = AssertRestrictiveForeignKey(
            plan,
            typeof(AcademicYear),
            nameof(CurriculumPlan.SchoolId),
            nameof(CurriculumPlan.AcademicYearId));
        Assert.Equal(
            new[] { nameof(AcademicYear.SchoolId), nameof(AcademicYear.Id) },
            academicYearForeignKey.PrincipalKey.Properties
                .Select(property => property.Name));
        AssertRestrictiveForeignKey(
            plan,
            typeof(CurriculumPlan),
            nameof(CurriculumPlan.PreviousVersionPlanId));
        AssertRestrictiveForeignKey(
            plan,
            typeof(CurriculumPlan),
            nameof(CurriculumPlan.CopiedFromPlanId));
        AssertRestrictiveForeignKey(
            plan,
            typeof(CurriculumPlan),
            nameof(CurriculumPlan.SupersededByPlanId));

        var auditEvent = model.FindEntityType(typeof(CurriculumPlanAuditEvent))!;
        AssertRestrictiveForeignKey(
            auditEvent,
            typeof(CurriculumPlan),
            nameof(CurriculumPlanAuditEvent.PlanId));
        AssertRestrictiveForeignKey(
            auditEvent,
            typeof(School),
            nameof(CurriculumPlanAuditEvent.SchoolId));
        var auditYearForeignKey = AssertRestrictiveForeignKey(
            auditEvent,
            typeof(AcademicYear),
            nameof(CurriculumPlanAuditEvent.SchoolId),
            nameof(CurriculumPlanAuditEvent.AcademicYearId));
        Assert.Equal(
            new[] { nameof(AcademicYear.SchoolId), nameof(AcademicYear.Id) },
            auditYearForeignKey.PrincipalKey.Properties
                .Select(property => property.Name));
        Assert.Equal(
            500,
            auditEvent.FindProperty(nameof(CurriculumPlanAuditEvent.Reason))!
                .GetMaxLength());
    }

    private static Microsoft.EntityFrameworkCore.Metadata.IForeignKey
        AssertRestrictiveForeignKey(
        Microsoft.EntityFrameworkCore.Metadata.IEntityType entity,
        Type principalType,
        params string[] propertyNames)
    {
        var foreignKey = Assert.Single(
            entity.GetForeignKeys(),
            key => key.PrincipalEntityType.ClrType == principalType &&
                key.Properties.Select(property => property.Name)
                    .SequenceEqual(propertyNames));

        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        return foreignKey;
    }
}
