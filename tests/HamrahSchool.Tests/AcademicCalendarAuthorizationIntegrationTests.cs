using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamrahSchool.API.Contracts.AcademicCalendarTemplates;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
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

public sealed class AcademicCalendarAuthorizationIntegrationTests : IAsyncLifetime
{
    private readonly CalendarAuthorizationFactory _factory = new();
    private HttpClient _client = null!;
    private Guid _schoolId;
    private Guid _otherSchoolId;
    private Guid _principalId;
    private Guid _teacherId;
    private Guid _headTeacherId;
    private Guid _teachingDirectorId;
    private Guid _supervisorId;
    private Guid _systemAdminId;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<SchoolDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<ApplicationRole>>();

        var school = new School("مکتب تقویم مجاز");
        var otherSchool = new School("مکتب تقویم دیگر");
        db.Schools.AddRange(school, otherSchool);
        await db.SaveChangesAsync();
        _schoolId = school.Id;
        _otherSchoolId = otherSchool.Id;

        _principalId = (await CreateUserAsync(users, "calendar-principal")).Id;
        _teacherId = (await CreateUserAsync(users, "calendar-teacher")).Id;
        _headTeacherId = (await CreateUserAsync(users, "calendar-headteacher")).Id;
        _teachingDirectorId = (await CreateUserAsync(users, "calendar-director")).Id;
        _supervisorId = (await CreateUserAsync(users, "calendar-supervisor")).Id;
        var admin = await CreateUserAsync(users, "calendar-admin");
        _systemAdminId = admin.Id;
        Assert.True((await users.AddToRoleAsync(admin, RoleNames.SystemAdmin)).Succeeded);

        await AddMembershipRoleAsync(db, roles, _principalId, school.Id, RoleNames.SchoolPrincipal);
        await AddMembershipRoleAsync(db, roles, _teacherId, school.Id, RoleNames.Teacher);
        await AddMembershipRoleAsync(db, roles, _headTeacherId, school.Id, RoleNames.HeadTeacher);
        await AddMembershipRoleAsync(db, roles, _teachingDirectorId, school.Id, RoleNames.TeachingDirector);
        await AddMembershipRoleAsync(db, roles, _supervisorId, school.Id, RoleNames.EducationSupervisor);
        await db.SaveChangesAsync();
        SetActor(_principalId);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Viewer_CanSeePublicAndOwnSchoolTemplates_ButNotOtherSchoolTemplates()
    {
        Guid publicId;
        Guid ownId;
        Guid foreignId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var global = MakeTemplate("تقویم عمومی", null);
            var own = MakeTemplate("تقویم خودی", _schoolId);
            var foreign = MakeTemplate("تقویم محرمانه", _otherSchoolId);
            db.AcademicCalendarTemplates.AddRange(global, own, foreign);
            await db.SaveChangesAsync();
            publicId = global.Id;
            ownId = own.Id;
            foreignId = foreign.Id;
        }

        SetActor(_teacherId);
        var list = await _client.GetFromJsonAsync<List<AcademicCalendarTemplateResponse>>(
            "/api/academic-calendar-templates");
        Assert.NotNull(list);
        Assert.Contains(list, item => item.Id == publicId);
        Assert.Contains(list, item => item.Id == ownId);
        Assert.DoesNotContain(list, item => item.Id == foreignId);

        var ownDetails = await _client.GetAsync($"/api/academic-calendar-templates/{ownId}");
        var foreignDetails = await _client.GetAsync($"/api/academic-calendar-templates/{foreignId}");
        var effectiveOwn = await _client.GetAsync(
            $"/api/schools/{_schoolId}/academic-calendar-template");
        var effectiveForeign = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/academic-calendar-template");

        Assert.Equal(HttpStatusCode.OK, ownDetails.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignDetails.StatusCode);
        Assert.Equal(HttpStatusCode.OK, effectiveOwn.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, effectiveForeign.StatusCode);
    }

    [Fact]
    public async Task AllNonPrincipalSchoolRoles_CanViewOwnCalendarOnly()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            db.AcademicCalendarTemplates.Add(MakeTemplate("تقویم مدرسه", _schoolId));
            await db.SaveChangesAsync();
        }

        foreach (var userId in new[] { _teacherId, _headTeacherId, _teachingDirectorId, _supervisorId })
        {
            SetActor(userId);
            var own = await _client.GetAsync(
                $"/api/schools/{_schoolId}/academic-calendar-template");
            var other = await _client.GetAsync(
                $"/api/schools/{_otherSchoolId}/academic-calendar-template");
            Assert.Equal(HttpStatusCode.OK, own.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        }
    }

    [Fact]
    public async Task Principal_CanCreateUpdateAndToggleOwnTemplate_ButCannotTouchOtherSchool()
    {
        Guid ownTemplateId;
        Guid foreignTemplateId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var own = MakeTemplate("قالب خودی", _schoolId);
            own.Deactivate();
            var foreign = MakeTemplate("قالب مکتب دیگر", _otherSchoolId);
            foreign.Deactivate();
            db.AcademicCalendarTemplates.AddRange(own, foreign);
            await db.SaveChangesAsync();
            ownTemplateId = own.Id;
            foreignTemplateId = foreign.Id;
        }

        var ownUpdate = await _client.PutAsJsonAsync(
            $"/api/academic-calendar-templates/{ownTemplateId}",
            UpdateRequest("قالب ویرایش‌شده"));
        var ownActivate = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{ownTemplateId}/activate", null);
        var ownDeactivate = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{ownTemplateId}/deactivate", null);
        var foreignUpdate = await _client.PutAsJsonAsync(
            $"/api/academic-calendar-templates/{foreignTemplateId}",
            UpdateRequest("تغییر غیرمجاز"));
        var foreignActivate = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{foreignTemplateId}/activate", null);
        var foreignDeactivate = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{foreignTemplateId}/deactivate", null);
        var foreignCreate = await _client.PostAsJsonAsync(
            "/api/academic-calendar-templates", CreateRequest("ایجاد غیرمجاز", _otherSchoolId));

        Assert.Equal(HttpStatusCode.OK, ownUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownActivate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignActivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignCreate.StatusCode);

        var ownCreate = await _client.PostAsJsonAsync(
            "/api/academic-calendar-templates",
            CreateRequest("قالب جدید خودی", _schoolId, ClimateZone.Hot));
        Assert.Equal(HttpStatusCode.Created, ownCreate.StatusCode);
    }

    [Fact]
    public async Task OnlySystemAdmin_CanManageGlobalTemplates()
    {
        var globalCreateAsPrincipal = await _client.PostAsJsonAsync(
            "/api/academic-calendar-templates", CreateRequest("عمومی ممنوع", null));
        Assert.Equal(HttpStatusCode.Forbidden, globalCreateAsPrincipal.StatusCode);

        Guid globalId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var global = MakeTemplate("قالب عمومی", null);
            global.Deactivate();
            db.AcademicCalendarTemplates.Add(global);
            await db.SaveChangesAsync();
            globalId = global.Id;
        }

        var publicReadAsTeacher = await _client.GetAsync(
            $"/api/academic-calendar-templates/{globalId}");
        Assert.Equal(HttpStatusCode.OK, publicReadAsTeacher.StatusCode);

        SetActor(_systemAdminId);
        var globalCreateAsAdmin = await _client.PostAsJsonAsync(
            "/api/academic-calendar-templates", CreateRequest("عمومی جدید", null));
        var globalActivateAsAdmin = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{globalId}/activate", null);
        var globalDeactivateAsAdmin = await _client.PatchAsync(
            $"/api/academic-calendar-templates/{globalId}/deactivate", null);

        Assert.Equal(HttpStatusCode.Created, globalCreateAsAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, globalActivateAsAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, globalDeactivateAsAdmin.StatusCode);
    }

    private void SetActor(Guid userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-UserId");
        _client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
    }

    private static AcademicCalendarTemplate MakeTemplate(string name, Guid? schoolId) =>
        new(name, ClimateZone.Cold, 100, 110, 120, 130, 140, 150, 160, 170, schoolId);

    private static CreateAcademicCalendarTemplateRequest CreateRequest(
        string name,
        Guid? schoolId,
        ClimateZone climateZone = ClimateZone.Cold) =>
        new(name, climateZone, 100, 110, 120, 130, 140, 150, 160, 170, schoolId);

    private static UpdateAcademicCalendarTemplateRequest UpdateRequest(string name) =>
        new(name, ClimateZone.Cold, 101, 111, 121, 131, 141, 151, 161, 171);

    private static async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> users,
        string name)
    {
        var user = new ApplicationUser { UserName = name, IsActive = true };
        var result = await users.CreateAsync(user, "StrongPass123!");
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(x => x.Description)));
        return user;
    }

    private static async Task AddMembershipRoleAsync(
        SchoolDbContext db,
        RoleManager<ApplicationRole> roles,
        Guid userId,
        Guid schoolId,
        string roleName)
    {
        var role = await roles.FindByNameAsync(roleName);
        Assert.NotNull(role);
        var membership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(), UserId = userId, SchoolId = schoolId,
            IsActive = true, CreatedAt = DateTime.UtcNow
        };
        db.SchoolUserMemberships.Add(membership);
        db.MembershipRoles.Add(new MembershipRole
        {
            Id = Guid.NewGuid(), MembershipId = membership.Id, RoleId = role.Id,
            AssignedAtUtc = DateTime.UtcNow, IsActive = true
        });
    }

    private sealed class CalendarAuthorizationFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public CalendarAuthorizationFactory()
        {
            _connection.Open();
            var options = new DbContextOptionsBuilder<SchoolDbContext>()
                .UseSqlite(_connection).Options;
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
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
