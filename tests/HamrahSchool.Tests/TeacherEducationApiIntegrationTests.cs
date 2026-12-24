using System.Net;
using System.Net.Http.Json;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using HamrahSchool.Infrastructure.Identity;

namespace HamrahSchool.Tests;

public class TeacherEducationApiIntegrationTests
{
    private const string BaseRoute = "/api/schools";

    [Fact]
    public async Task Create_List_Get_And_Update_Education_Should_Work()
    {
        using var factory = new TeacherEducationApiFactory();
        using var client = factory.CreateClient();

        var data = await SeedAsync(factory);

        var firstResponse = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations",
            new
            {
                degree = "لیسانس",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه هرات",
                graduationYear = 1398
            });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var secondResponse = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations",
            new
            {
                degree = "ماستری",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه کابل",
                graduationYear = 1402
            });

        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        var secondRecord =
            await secondResponse.Content.ReadFromJsonAsync<EducationDto>();

        Assert.NotNull(secondRecord);

        var listResponse = await client.GetAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var records =
            await listResponse.Content.ReadFromJsonAsync<List<EducationDto>>();

        Assert.NotNull(records);
        Assert.Equal(2, records.Count);
        Assert.Equal(1402, records[0].GraduationYear);
        Assert.Equal(1398, records[1].GraduationYear);

        var getResponse = await client.GetAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations/{secondRecord.Id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var updateResponse = await client.PutAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations/{secondRecord.Id}",
            new
            {
                degree = "ماستری عالی",
                fieldOfStudy = "ریاضی کاربردی",
                institutionName = "دانشگاه کابل",
                graduationYear = 1402
            });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated =
            await updateResponse.Content.ReadFromJsonAsync<EducationDto>();

        Assert.NotNull(updated);
        Assert.Equal("ماستری عالی", updated.Degree);
        Assert.Equal("ریاضی کاربردی", updated.FieldOfStudy);
    }

    [Fact]
    public async Task Create_Education_With_Invalid_Data_Should_Return_BadRequest()
    {
        using var factory = new TeacherEducationApiFactory();
        using var client = factory.CreateClient();

        var data = await SeedAsync(factory);

        var response = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations",
            new
            {
                degree = "",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه هرات",
                graduationYear = 1400
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_Education_For_Nonexistent_Teacher_Should_Return_NotFound()
    {
        using var factory = new TeacherEducationApiFactory();
        using var client = factory.CreateClient();

        var data = await SeedAsync(factory);

        var response = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{Guid.NewGuid()}/educations",
            new
            {
                degree = "لیسانس",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه هرات",
                graduationYear = 1400
            });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Teacher_From_Another_School_Should_Not_Be_Accessible()
    {
        using var factory = new TeacherEducationApiFactory();
        using var client = factory.CreateClient();

        var data = await SeedAsync(factory);

        var response = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.OtherTeacherId}/educations",
            new
            {
                degree = "لیسانس",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه هرات",
                graduationYear = 1400
            });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Education_Should_Not_Be_Read_Or_Updated_Under_Wrong_Teacher()
    {
        using var factory = new TeacherEducationApiFactory();
        using var client = factory.CreateClient();

        var data = await SeedAsync(factory);

        var createResponse = await client.PostAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.TeacherId}/educations",
            new
            {
                degree = "لیسانس",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه هرات",
                graduationYear = 1400
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var record =
            await createResponse.Content.ReadFromJsonAsync<EducationDto>();

        Assert.NotNull(record);

        var wrongTeacherGet = await client.GetAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.OtherTeacherId}/educations/{record.Id}");

        Assert.Equal(HttpStatusCode.NotFound, wrongTeacherGet.StatusCode);

        var wrongTeacherUpdate = await client.PutAsJsonAsync(
            $"{BaseRoute}/{data.SchoolId}/teachers/{data.OtherTeacherId}/educations/{record.Id}",
            new
            {
                degree = "ماستری",
                fieldOfStudy = "ریاضی",
                institutionName = "دانشگاه کابل",
                graduationYear = 1402
            });

        Assert.Equal(HttpStatusCode.NotFound, wrongTeacherUpdate.StatusCode);
    }

private static async Task<TestData> SeedAsync(
    TeacherEducationApiFactory factory)
{
    using var scope = factory.Services.CreateScope();

    var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

    await db.Database.EnsureCreatedAsync();

    // کاربر فعال آزمایشی برای ActiveUserMiddleware
    var testUserId = Guid.Parse(
        "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    db.Users.Add(new ApplicationUser
    {
        Id = testUserId,
        UserName = "IntegrationTestUser",
        NormalizedUserName = "INTEGRATIONTESTUSER",
        IsActive = true,
        SecurityStamp = Guid.NewGuid().ToString(),
        ConcurrencyStamp = Guid.NewGuid().ToString()
    });

    var school = new School("مکتب آزمایشی تست");
    var otherSchool = new School("مکتب دوم آزمایشی");

    db.Schools.AddRange(school, otherSchool);

    var teacher = CreateTeacher(
        school.Id,
        "TCH-0001",
        "علی",
        "احمدی");

    var otherTeacher = CreateTeacher(
        otherSchool.Id,
        "TCH-0001",
        "احمد",
        "محمدی");

    db.Teachers.AddRange(teacher, otherTeacher);

    await db.SaveChangesAsync();

    var principalRole = await db.Roles.SingleAsync(
        r => r.Name == RoleNames.SchoolPrincipal);

    var membership = new SchoolUserMembership
    {
        Id = Guid.NewGuid(),
        UserId = testUserId,
        SchoolId = school.Id,
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };

    db.SchoolUserMemberships.Add(membership);

    db.MembershipRoles.Add(new MembershipRole
    {
        Id = Guid.NewGuid(),
        MembershipId = membership.Id,
        RoleId = principalRole.Id,
        AssignedAtUtc = DateTime.UtcNow,
        IsActive = true
    });

    await db.SaveChangesAsync();

    return new TestData(
        school.Id,
        teacher.Id,
        otherTeacher.Id);
}
    private static Teacher CreateTeacher(
        Guid schoolId,
        string teacherNumber,
        string firstName,
        string lastName)
    {
        var teacher = new Teacher(
            schoolId,
            teacherNumber,
            firstName,
            lastName,
            "محمد",
            TeacherGender.Male);

        teacher.UpdatePersonalInfo(
            firstName,
            lastName,
            "محمد",
            "احمد",
            TeacherGender.Male,
            null,
            null,
            null,
            null,
            null);

        return teacher;
    }

    private sealed record TestData(
        Guid SchoolId,
        Guid TeacherId,
        Guid OtherTeacherId);

    private sealed record EducationDto(
        Guid Id,
        Guid TeacherId,
        string Degree,
        string FieldOfStudy,
        string InstitutionName,
        int GraduationYear,
        DateTime CreatedAtUtc);
}

public sealed class TeacherEducationApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public TeacherEducationApiFactory()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var db = new SchoolDbContext(options);
        db.Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<SchoolDbContext>>();
            services.RemoveAll<SchoolDbContext>();

            services.AddDbContext<SchoolDbContext>(options =>
                options.UseSqlite(_connection));

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "Test";
                options.DefaultChallengeScheme = "Test";
                options.DefaultScheme = "Test";
            })
            .AddScheme<
                Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
                TestAuthenticationHandler>(
                "Test",
                _ => { });

            var automationService = services.FirstOrDefault(
                descriptor =>
                    descriptor.ServiceType
                        == typeof(Microsoft.Extensions.Hosting.IHostedService)
                    && descriptor.ImplementationType
                        == typeof(AcademicYearAutomationService));

            if (automationService is not null)
            {
                services.Remove(automationService);
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
