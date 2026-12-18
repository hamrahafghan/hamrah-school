using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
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
using Xunit;

namespace HamrahSchool.Tests;

public sealed class SchoolMembershipApiIntegrationTests : IAsyncLifetime
{
    private readonly MembershipTestFactory _factory = new();

    private HttpClient _client = null!;

    private Guid _schoolId;
    private Guid _otherSchoolId;

    private Guid _principalUserId;
    private Guid _targetUserId;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();

        var services = scope.ServiceProvider;

        var db = services.GetRequiredService<SchoolDbContext>();

        var userManager =
            services.GetRequiredService<UserManager<ApplicationUser>>();

        var roleManager =
            services.GetRequiredService<RoleManager<ApplicationRole>>();

        var school = new School("مکتب آزمایشی عضویت");
        var otherSchool = new School("مکتب دوم آزمایشی");

        db.Schools.AddRange(school, otherSchool);

        await db.SaveChangesAsync();

        _schoolId = school.Id;
        _otherSchoolId = otherSchool.Id;

        var principal = await CreateUserAsync(
            userManager,
            "membership-principal");

        var target = await CreateUserAsync(
            userManager,
            "membership-target");

        _principalUserId = principal.Id;
        _targetUserId = target.Id;

        var principalRole = await roleManager.FindByNameAsync(
            RoleNames.SchoolPrincipal);

        Assert.NotNull(principalRole);

        var principalMembership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(),
            UserId = principal.Id,
            SchoolId = _schoolId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.SchoolUserMemberships.Add(principalMembership);

        db.MembershipRoles.Add(new MembershipRole
        {
            Id = Guid.NewGuid(),
            MembershipId = principalMembership.Id,
            RoleId = principalRole.Id,
            AssignedAtUtc = DateTime.UtcNow,
            IsActive = true
        });

        await db.SaveChangesAsync();

        _client.DefaultRequestHeaders.Add(
            "X-Test-UserId",
            _principalUserId.ToString());
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task AnonymousUser_CannotAccessMemberships()
    {
        using var anonymousClient = _factory.CreateClient();

        var response = await anonymousClient.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task SchoolPrincipal_CannotAccessAnotherSchool()
    {
        var response = await _client.GetAsync(
            $"/api/schools/{_otherSchoolId}/memberships");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task SchoolPrincipal_CannotAssignOrRevokePrincipalRole()
    {
        var membershipId = await CreateMembershipDirectlyAsync(
            _targetUserId,
            _schoolId);

        var assignResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membershipId}/roles",
            new ChangeMembershipRoleRequest(
                RoleNames.SchoolPrincipal));

        Assert.Equal(
            HttpStatusCode.Forbidden,
            assignResponse.StatusCode);

        // افزودن مستقیم نقش برای آزمایش عملیات لغو
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            var role = await db.Roles
                .FirstAsync(x => x.Name == RoleNames.SchoolPrincipal);

            db.MembershipRoles.Add(new MembershipRole
            {
                Id = Guid.NewGuid(),
                MembershipId = membershipId,
                RoleId = role.Id,
                AssignedAtUtc = DateTime.UtcNow,
                IsActive = true
            });

            await db.SaveChangesAsync();
        }

        var revokeResponse = await _client.DeleteAsync(
            $"/api/schools/{_schoolId}/memberships/" +
            $"{membershipId}/roles/{RoleNames.SchoolPrincipal}");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            revokeResponse.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_CanAssignAndRevokePrincipalRole()
    {
        Guid adminUserId;

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var admin = await CreateUserAsync(
                userManager,
                "membership-system-admin");

            var addRoleResult = await userManager.AddToRoleAsync(
                admin,
                RoleNames.SystemAdmin);

            Assert.True(
                addRoleResult.Succeeded,
                string.Join(
                    ", ",
                    addRoleResult.Errors.Select(x => x.Description)));

            adminUserId = admin.Id;
        }

        using var adminClient = _factory.CreateClient();

        adminClient.DefaultRequestHeaders.Add(
            "X-Test-UserId",
            adminUserId.ToString());

        var createResponse = await adminClient.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships",
            new CreateSchoolMembershipRequest(
                _targetUserId,
                null,
                new List<string>(),
                "ایجاد عضویت برای آزمایش"));

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        var createdMembership =
            await createResponse.Content.ReadFromJsonAsync<
                SchoolMembershipDto>();

        Assert.NotNull(createdMembership);

        var membershipId = createdMembership.Id;

        var assignResponse = await adminClient.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membershipId}/roles",
            new ChangeMembershipRoleRequest(
                RoleNames.SchoolPrincipal));

        Assert.Equal(
            HttpStatusCode.OK,
            assignResponse.StatusCode);

        var revokeResponse = await adminClient.DeleteAsync(
            $"/api/schools/{_schoolId}/memberships/" +
            $"{membershipId}/roles/{RoleNames.SchoolPrincipal}");

        Assert.Equal(
            HttpStatusCode.OK,
            revokeResponse.StatusCode);
    }

    [Fact]
    public async Task MembershipStatus_RecordsHistoryWithoutDuplicates()
    {
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships",
            new CreateSchoolMembershipRequest(
                _targetUserId,
                null,
                new List<string>(),
                "عضویت آزمایشی"));

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        var membership =
            await createResponse.Content.ReadFromJsonAsync<
                SchoolMembershipDto>();

        Assert.NotNull(membership);

        var membershipId = membership.Id;

        // غیرفعال‌سازی اول
        var firstChange = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membershipId}/status",
            new ChangeSchoolMembershipStatusRequest(
                false,
                "غیرفعال‌سازی آزمایشی"));

        Assert.Equal(
            HttpStatusCode.OK,
            firstChange.StatusCode);

        // تکرار همان وضعیت نباید تاریخچه جدید ایجاد کند.
        var secondChange = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membershipId}/status",
            new ChangeSchoolMembershipStatusRequest(
                false,
                "تکرار درخواست"));

        Assert.Equal(
            HttpStatusCode.OK,
            secondChange.StatusCode);

        var history = await _client.GetFromJsonAsync<
            List<SchoolMembershipHistoryDto>>(
            $"/api/schools/{_schoolId}/memberships/{membershipId}/history");

        Assert.NotNull(history);

        // یک رویداد ایجاد + یک رویداد غیرفعال‌سازی
        Assert.Equal(2, history.Count);

        // رویداد ایجاد عضویت
        Assert.True(history.Any(x =>
            x.PreviousIsActive == null &&
            x.NewIsActive == true));

        // رویداد غیرفعال‌سازی
        Assert.True(history.Any(x =>
            x.PreviousIsActive == true &&
            x.NewIsActive == false));
    }


    [Fact]
    public async Task MembershipStatus_CanReactivateExistingMembership()
    {
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships",
            new CreateSchoolMembershipRequest(
                _targetUserId, null, new List<string>(), "ایجاد"));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content
            .ReadFromJsonAsync<SchoolMembershipDto>();

        Assert.NotNull(created);

        var deactivateResponse = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{created.Id}/status",
            new ChangeSchoolMembershipStatusRequest(false, "تعطیل"));

        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        var reactivateResponse = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{created.Id}/status",
            new ChangeSchoolMembershipStatusRequest(true, "بازگشت"));

        Assert.Equal(HttpStatusCode.OK, reactivateResponse.StatusCode);

        var reactivated = await reactivateResponse.Content
            .ReadFromJsonAsync<SchoolMembershipDto>();

        Assert.NotNull(reactivated);
        Assert.Equal(created.Id, reactivated.Id);
        Assert.True(reactivated.IsActive);
        Assert.Null(reactivated.DeactivatedAt);

        var history = await _client.GetFromJsonAsync<
            List<SchoolMembershipHistoryDto>>(
            $"/api/schools/{_schoolId}/memberships/{created.Id}/history");

        Assert.NotNull(history);
        Assert.Equal(3, history.Count);

        Assert.Contains(history, x =>
            x.PreviousIsActive == null && x.NewIsActive);

        Assert.Contains(history, x =>
            x.PreviousIsActive == true && !x.NewIsActive);

        Assert.Contains(history, x =>
            x.PreviousIsActive == false && x.NewIsActive);
    }

    [Fact]
    public async Task InactiveMembership_CannotReceiveNewRole()
    {
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships",
            new CreateSchoolMembershipRequest(
                _targetUserId, null, new List<string>(), "ایجاد"));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var membership = await createResponse.Content
            .ReadFromJsonAsync<SchoolMembershipDto>();

        Assert.NotNull(membership);

        var deactivateResponse = await _client.PatchAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membership.Id}/status",
            new ChangeSchoolMembershipStatusRequest(false, "غیرفعال"));

        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        var assignResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/memberships/{membership.Id}/roles",
            new ChangeMembershipRoleRequest(RoleNames.Teacher));

        Assert.Equal(HttpStatusCode.Conflict, assignResponse.StatusCode);
    }

    [Fact]
    public async Task InactivePrincipalMembership_CannotManageSchoolMemberships()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            var principalMembership = await db.SchoolUserMemberships
                .FirstAsync(x =>
                    x.UserId == _principalUserId &&
                    x.SchoolId == _schoolId);

            principalMembership.IsActive = false;
            principalMembership.DeactivatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
        }

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ActiveUser_CanAccessMemberships()
    {
        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InactiveUser_CannotAccessMemberships()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            var user = await db.Users
                .SingleAsync(x => x.Id == _principalUserId);

            user.IsActive = false;

            await db.SaveChangesAsync();
        }

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task DeletedUser_CannotAccessMemberships()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await CreateUserAsync(
                userManager,
                "deleted-middleware-user");

            var deleteResult = await userManager.DeleteAsync(user);

            Assert.True(
                deleteResult.Succeeded,
                string.Join(
                    ", ",
                    deleteResult.Errors.Select(x => x.Description)));

            _targetUserId = user.Id;
        }

        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Test-UserId",
            _targetUserId.ToString());

        var response = await client.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedUser_WithInvalidId_IsRejected()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Test-InvalidClaim",
            "not-a-valid-guid");

        var response = await client.GetAsync(
            $"/api/schools/{_schoolId}/memberships");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = $"{userName}@example.com",
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(
            user,
            "StrongPass123!");

        Assert.True(
            result.Succeeded,
            string.Join(
                ", ",
                result.Errors.Select(x => x.Description)));

        return user;
    }

    private async Task<Guid> CreateMembershipDirectlyAsync(
        Guid userId,
        Guid schoolId)
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        var membership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SchoolId = schoolId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.SchoolUserMemberships.Add(membership);

        await db.SaveChangesAsync();

        return membership.Id;
    }

    private sealed class TestAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult>
            HandleAuthenticateAsync()
        {
            if (Request.Headers.TryGetValue(
                    "X-Test-InvalidClaim",
                    out var invalidClaimValue))
            {
                var invalidClaims = new[]
                {
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        invalidClaimValue.ToString()),

                    new Claim(
                        ClaimTypes.Name,
                        "InvalidTestUser")
                };

                var invalidIdentity = new ClaimsIdentity(
                    invalidClaims,
                    Scheme.Name);

                var invalidPrincipal = new ClaimsPrincipal(
                    invalidIdentity);

                var invalidTicket = new AuthenticationTicket(
                    invalidPrincipal,
                    Scheme.Name);

                return Task.FromResult(
                    AuthenticateResult.Success(invalidTicket));
            }

            if (!Request.Headers.TryGetValue(
                    "X-Test-UserId",
                    out var userIdValue))
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            if (!Guid.TryParse(
                    userIdValue.ToString(),
                    out var userId))
            {
                return Task.FromResult(
                    AuthenticateResult.Fail("Invalid test user id."));
            }

            var claims = new[]
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    userId.ToString())
            };

            var identity = new ClaimsIdentity(
                claims,
                Scheme.Name);

            var principal = new ClaimsPrincipal(identity);

            var ticket = new AuthenticationTicket(
                principal,
                Scheme.Name);

            return Task.FromResult(
                AuthenticateResult.Success(ticket));
        }
    }

    private sealed class MembershipTestFactory
        : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection;

        public MembershipTestFactory()
        {
            _connection = new SqliteConnection(
                "Data Source=:memory:");

            _connection.Open();

            var options = new DbContextOptionsBuilder<SchoolDbContext>()
                .UseSqlite(_connection)
                .Options;

            using var db = new SchoolDbContext(options);

            db.Database.EnsureCreated();
        }

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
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
                    AuthenticationSchemeOptions,
                    TestAuthenticationHandler>(
                    "Test",
                    _ => { });

                var automationService = services.FirstOrDefault(
                    descriptor =>
                        descriptor.ServiceType == typeof(IHostedService) &&
                        descriptor.ImplementationType ==
                        typeof(AcademicYearAutomationService));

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
}
