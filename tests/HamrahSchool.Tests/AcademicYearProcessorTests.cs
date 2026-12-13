using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HamrahSchool.Tests;

public class AcademicYearProcessorTests
{
    private static async Task<(SqliteConnection Connection, SchoolDbContext Db, School School)>
        CreateDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new SchoolDbContext(options);

        await db.Database.EnsureCreatedAsync();

        var school = new School("Test School");
        db.Schools.Add(school);

        await db.SaveChangesAsync();

        return (connection, db, school);
    }

    private static AcademicYearProcessor CreateProcessor()
    {
        return new AcademicYearProcessor(
            NullLogger<AcademicYearProcessor>.Instance);
    }

    [Fact]
    public async Task Processor_Should_Activate_Year_On_StartDate()
    {
        var (connection, db, school) = await CreateDatabaseAsync();

        try
        {
            var year = new AcademicYear(
                school.Id,
                "1405",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            db.AcademicYears.Add(year);
            await db.SaveChangesAsync();

            await CreateProcessor().ProcessSchoolAsync(
                db,
                school.Id,
                new DateOnly(2026, 3, 21),
                CancellationToken.None);

            Assert.Equal(AcademicYearStatus.Active, year.Status);

            Assert.Equal(
                1,
                await db.AcademicYearStatusHistories.CountAsync());
        }
        finally
        {
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Processor_Should_Keep_Year_Active_On_ClosureDate()
    {
        var (connection, db, school) = await CreateDatabaseAsync();

        try
        {
            var year = new AcademicYear(
                school.Id,
                "1405",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            year.Activate();

            db.AcademicYears.Add(year);
            await db.SaveChangesAsync();

            await CreateProcessor().ProcessSchoolAsync(
                db,
                school.Id,
                new DateOnly(2027, 3, 20),
                CancellationToken.None);

            Assert.Equal(AcademicYearStatus.Active, year.Status);

            await CreateProcessor().ProcessSchoolAsync(
                db,
                school.Id,
                new DateOnly(2027, 3, 21),
                CancellationToken.None);

            Assert.Equal(AcademicYearStatus.Closed, year.Status);

            Assert.Equal(
                1,
                await db.AcademicYearStatusHistories.CountAsync());
        }
        finally
        {
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Processor_Should_Not_Activate_Year_During_Gap_Between_Years()
    {
        var (connection, db, school) = await CreateDatabaseAsync();

        try
        {
            var firstYear = new AcademicYear(
                school.Id,
                "1405",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            firstYear.Activate();

            var secondYear = new AcademicYear(
                school.Id,
                "1406",
                new DateOnly(2027, 3, 22),
                new DateOnly(2028, 3, 19));

            db.AcademicYears.AddRange(firstYear, secondYear);
            await db.SaveChangesAsync();

            await CreateProcessor().ProcessSchoolAsync(
                db,
                school.Id,
                new DateOnly(2027, 3, 21),
                CancellationToken.None);

            Assert.Equal(AcademicYearStatus.Closed, firstYear.Status);
            Assert.Equal(AcademicYearStatus.Upcoming, secondYear.Status);

            Assert.Empty(
                await db.AcademicYears
                    .Where(a => a.Status == AcademicYearStatus.Active)
                    .ToListAsync());

            Assert.Equal(
                1,
                await db.AcademicYearStatusHistories.CountAsync());
        }
        finally
        {
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Processor_Should_Catch_Up_After_Multiple_Missed_Years()
    {
        var (connection, db, school) = await CreateDatabaseAsync();

        try
        {
            var firstYear = new AcademicYear(
                school.Id,
                "1405",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            var secondYear = new AcademicYear(
                school.Id,
                "1406",
                new DateOnly(2027, 3, 22),
                new DateOnly(2028, 3, 19));

            var thirdYear = new AcademicYear(
                school.Id,
                "1407",
                new DateOnly(2028, 3, 20),
                new DateOnly(2029, 3, 19));

            db.AcademicYears.AddRange(
                firstYear,
                secondYear,
                thirdYear);

            await db.SaveChangesAsync();

            await CreateProcessor().ProcessSchoolAsync(
                db,
                school.Id,
                new DateOnly(2028, 6, 1),
                CancellationToken.None);

            Assert.Equal(AcademicYearStatus.Closed, firstYear.Status);
            Assert.Equal(AcademicYearStatus.Closed, secondYear.Status);
            Assert.Equal(AcademicYearStatus.Active, thirdYear.Status);

            Assert.Equal(
                3,
                await db.AcademicYearStatusHistories.CountAsync());
        }
        finally
        {
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
