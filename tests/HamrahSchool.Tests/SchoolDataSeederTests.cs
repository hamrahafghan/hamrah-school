using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class SchoolDataSeederTests
{
    [Fact]
    public async Task SeedAsync_DoesNotCreateCurriculumPlansWithoutAnActor()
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

        Assert.Empty(await db.CurriculumPlans.ToListAsync());
        Assert.Empty(await db.GradeSubjects.ToListAsync());

        await SchoolDataSeeder.SeedAsync(db);

        Assert.Empty(await db.CurriculumPlans.ToListAsync());
        Assert.Empty(await db.GradeSubjects.ToListAsync());
    }
}
