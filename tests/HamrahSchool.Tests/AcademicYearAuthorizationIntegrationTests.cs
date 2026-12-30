using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamrahSchool.Core.Entities;
using HamrahSchool.API.Services;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HamrahSchool.Tests;

public sealed class AcademicYearAuthorizationIntegrationTests : IAsyncLifetime
{
    private readonly AcademicYearAuthorizationFactory _factory = new();
    private HttpClient _client = null!;
    private Guid _schoolId;
    private Guid _otherSchoolId;
    private Guid _academicYearId;
    private Guid _otherAcademicYearId;
    private Guid _principalId;
    private Guid _teacherId;
    private Guid _systemAdminId;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<SchoolDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();

        var school = new School("مکتب مجاز آزمایش سال");
        var otherSchool = new School("مکتب غیرمجاز آزمایش سال");
        db.Schools.AddRange(school, otherSchool);

        var year = new AcademicYear(
            school.Id,
            "۲۰۲۶-الف",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
        var otherYear = new AcademicYear(
            otherSchool.Id,
            "۲۰۲۶-ب",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
        db.AcademicYears.AddRange(year, otherYear);
        await db.SaveChangesAsync();

        _schoolId = school.Id;
        _otherSchoolId = otherSchool.Id;
        _academicYearId = year.Id;
        _otherAcademicYearId = otherYear.Id;

        var principal = await CreateUserAsync(userManager, "academic-year-principal");
        var teacher = await CreateUserAsync(userManager, "academic-year-teacher");
        var systemAdmin = await CreateUserAsync(userManager, "academic-year-admin");
        _principalId = principal.Id;
        _teacherId = teacher.Id;
        _systemAdminId = systemAdmin.Id;

        await userManager.AddToRoleAsync(systemAdmin, RoleNames.SystemAdmin);
        await AddMembershipRoleAsync(
            db,
            roleManager,
            principal.Id,
            school.Id,
            RoleNames.SchoolPrincipal);
        await AddMembershipRoleAsync(
            db,
            roleManager,
            teacher.Id,
            school.Id,
            RoleNames.Teacher);

        await db.SaveChangesAsync();
        SetActor(_principalId);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task SchoolPrincipal_CannotReadOrChangeAnotherSchoolsAcademicYears()
    {
        var listResponse = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/academic-years");
        var detailsResponse = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}");
        var historyResponse = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}/history");
        var updateResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}/dates",
            new { StartDate = new DateOnly(2026, 3, 22), EndDate = new DateOnly(2027, 3, 20) });
        var activateResponse = await _client.PatchAsync(
            $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}/activate",
            content: null);
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_otherSchoolId}/academic-years",
            new
            {
                Name = "سال غیرمجاز",
                StartDate = new DateOnly(2028, 3, 21),
                EndDate = new DateOnly(2029, 3, 20)
            });

        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, detailsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, historyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, activateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
    }

    [Fact]
    public async Task SchoolPrincipal_CanManageOwnSchool_WhileTeacherCanOnlyView()
    {
        var principalRead = await _client.GetAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}");
        var principalUpdate = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/dates",
            new { StartDate = new DateOnly(2026, 3, 22), EndDate = new DateOnly(2027, 3, 20) });

        Assert.Equal(HttpStatusCode.OK, principalRead.StatusCode);
        Assert.Equal(HttpStatusCode.OK, principalUpdate.StatusCode);

        SetActor(_teacherId);
        var teacherRead = await _client.GetAsync(
            $"/api/schools/{_schoolId}/academic-years");
        var teacherUpdate = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/dates",
            new { StartDate = new DateOnly(2026, 3, 23), EndDate = new DateOnly(2027, 3, 20) });

        Assert.Equal(HttpStatusCode.OK, teacherRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, teacherUpdate.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_CanAccessAcademicYearsAcrossSchools()
    {
        SetActor(_systemAdminId);

        var response = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ClosedYear_CannotBeReopenedByAnyRoleOrChanged()
    {
        var activate = await _client.PatchAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);

        var close = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/close", new { Reason = "test" });
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);

        var reopen = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/reopen", new { Reason = "test" });
        Assert.Equal(HttpStatusCode.NotFound, reopen.StatusCode);

        var reactivate = await _client.PatchAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, reactivate.StatusCode);

        var changeDates = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/dates",
            new { StartDate = new DateOnly(2026, 3, 22), EndDate = new DateOnly(2027, 3, 21) });
        Assert.Equal(HttpStatusCode.BadRequest, changeDates.StatusCode);

        var deactivate = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/deactivate", new { Reason = "test" });
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var year = await db.AcademicYears.SingleAsync(x => x.Id == _academicYearId);
            Assert.Equal(HamrahSchool.Core.Enums.AcademicYearStatus.Closed, year.Status);
        }

        SetActor(_systemAdminId);
        var adminReopen = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/reopen", new { Reason = "admin attempt" });
        Assert.Equal(HttpStatusCode.NotFound, adminReopen.StatusCode);

        SetActor(_principalId);
        foreach (var operation in new[] { "close", "deactivate" })
        {
            var response = await _client.PatchAsJsonAsync(
                $"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}/{operation}",
                new { Reason = "test" });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task InactiveMembershipOrRole_CannotAccessSchoolAcademicYears()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var membership = await db.SchoolUserMemberships
            .FirstAsync(x => x.UserId == _principalId && x.SchoolId == _schoolId);
        membership.IsActive = false;
        await db.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/schools/{_schoolId}/academic-years")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}")).StatusCode);

        membership.IsActive = true;
        var membershipRole = await db.MembershipRoles
            .FirstAsync(x => x.MembershipId == membership.Id);
        membershipRole.IsActive = false;
        await db.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/schools/{_schoolId}/academic-years")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/schools/{_otherSchoolId}/academic-years/{_otherAcademicYearId}")).StatusCode);
    }

    private void SetActor(Guid userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-UserId");
        _client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            IsActive = true
        };

        var result = await userManager.CreateAsync(user, "StrongPass123!");
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(x => x.Description)));
        return user;
    }

    private static async Task AddMembershipRoleAsync(
        SchoolDbContext db,
        RoleManager<ApplicationRole> roleManager,
        Guid userId,
        Guid schoolId,
        string roleName)
    {
        var role = await roleManager.FindByNameAsync(roleName);
        Assert.NotNull(role);

        var membership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SchoolId = schoolId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.SchoolUserMemberships.Add(membership);
        db.MembershipRoles.Add(new MembershipRole
        {
            Id = Guid.NewGuid(),
            MembershipId = membership.Id,
            RoleId = role.Id,
            AssignedAtUtc = DateTime.UtcNow,
            IsActive = true
        });
    }

    private sealed class AcademicYearAuthorizationFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public AcademicYearAuthorizationFactory()
        {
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
                services.AddDbContext<SchoolDbContext>(options => options.UseSqlite(_connection));

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "Test";
                    options.DefaultChallengeScheme = "Test";
                    options.DefaultScheme = "Test";
                }).AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>("Test", _ => { });

                var automation = services.FirstOrDefault(descriptor =>
                    descriptor.ServiceType == typeof(IHostedService) &&
                    descriptor.ImplementationType == typeof(AcademicYearAutomationService));
                if (automation is not null)
                    services.Remove(automation);
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                _connection.Dispose();
        }
    }

    private sealed class HeaderAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public HeaderAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-UserId", out var rawUserId) ||
                !Guid.TryParse(rawUserId.ToString(), out var userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                Scheme.Name);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
