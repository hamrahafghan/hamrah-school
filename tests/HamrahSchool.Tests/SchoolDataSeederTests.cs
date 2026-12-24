using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class SchoolDataSeederTests
{
    [Fact]
    public async Task SeedAsync_CreatesUnapprovedCurriculumAndKeepsItUnapprovedOnRerun()
    {
        await using var connection = new SqliteConnection(
            $"Data Source=SchoolSeeder-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SchoolDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Schools.Add(new School("مکتب آزمایشی Seeder"));
        await db.SaveChangesAsync();

        await SchoolDataSeeder.SeedAsync(db);

        var curriculum = await db.CurriculumPlans.SingleAsync();
        Assert.False(curriculum.IsApproved);
        Assert.Equal("۱۴۰۵", curriculum.EffectiveFromAcademicYear);

        var gradeSubjects = await db.GradeSubjects
            .Where(x => x.CurriculumPlanId == curriculum.Id)
            .ToListAsync();
        Assert.NotEmpty(gradeSubjects);
        Assert.Contains(gradeSubjects, x => x.GradeNumber == 1 && x.WeeklyHours == 6);
        Assert.Contains(gradeSubjects, x => x.GradeNumber == 12 && x.WeeklyHours == 6);

        await SchoolDataSeeder.SeedAsync(db);

        Assert.False((await db.CurriculumPlans.SingleAsync()).IsApproved);
        Assert.Equal(gradeSubjects.Count, await db.GradeSubjects
            .CountAsync(x => x.CurriculumPlanId == curriculum.Id));
    }
}
