using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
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
using Xunit;

namespace HamrahSchool.Tests;

public sealed class UserManagementApiIntegrationTests : IAsyncLifetime
{
    private readonly UserManagementTestFactory _factory = new();

    private HttpClient _client = null!;
    private Guid _adminId;
    private Guid _ordinaryUserId;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<ApplicationRole>>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        if (!await roleManager.RoleExistsAsync(RoleNames.SystemAdmin))
        {
            var roleResult = await roleManager.CreateAsync(
                new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Name = RoleNames.SystemAdmin
                });

            Assert.True(
                roleResult.Succeeded,
                string.Join(", ", roleResult.Errors.Select(x => x.Description)));
        }

        var admin = await CreateUserAsync(userManager, "user-test-admin");
        _adminId = admin.Id;

        var adminRoleResult = await userManager.AddToRoleAsync(
            admin,
            RoleNames.SystemAdmin);

        Assert.True(
            adminRoleResult.Succeeded,
            string.Join(", ", adminRoleResult.Errors.Select(x => x.Description)));

        var ordinaryUser = await CreateUserAsync(
            userManager,
            "user-test-ordinary");

        _ordinaryUserId = ordinaryUser.Id;

        _client.DefaultRequestHeaders.Add(
            "X-Test-UserId",
            _adminId.ToString());
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task AnonymousUser_CannotAccessUsersApi()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OrdinaryUser_CannotAccessUsersApi()
    {
        using var client = CreateClientFor(_ordinaryUserId);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ActiveSystemAdmin_CanAccessUsersApi()
    {
        var response = await _client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_CanCreateUser_WithoutAssigningAnyRole()
    {
        var request = new CreateUserRequest(
            "created-by-admin",
            "StrongPass123!",
            "created@example.com",
            "0700000000");

        var response = await _client.PostAsJsonAsync(
            "/api/users",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var createdUser = await response.Content.ReadFromJsonAsync<UserDto>();

        Assert.NotNull(createdUser);
        Assert.Equal("created-by-admin", createdUser.UserName);
        Assert.True(createdUser.IsActive);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByIdAsync(
            createdUser.Id.ToString());

        Assert.NotNull(user);

        var roles = await userManager.GetRolesAsync(user);

        Assert.Empty(roles);
    }

    [Fact]
    public async Task SystemAdmin_CannotDeactivateOwnAccount()
    {
        var response = await _client.PatchAsJsonAsync(
            $"/api/users/{_adminId}/status",
            new SetUserStatusRequest(false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var admin = await userManager.FindByIdAsync(_adminId.ToString());

        Assert.NotNull(admin);
        Assert.True(admin.IsActive);
    }

    [Fact]
    public async Task SystemAdmin_CanDeactivateAnotherUser()
    {
        var response = await _client.PatchAsJsonAsync(
            $"/api/users/{_ordinaryUserId}/status",
            new SetUserStatusRequest(false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByIdAsync(
            _ordinaryUserId.ToString());

        Assert.NotNull(user);
        Assert.False(user.IsActive);

        using var inactiveClient = CreateClientFor(_ordinaryUserId);

        var protectedResponse = await inactiveClient.GetAsync("/api/users");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            protectedResponse.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_AfterRoleRemoval_LosesAccessImmediately()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var admin = await userManager.FindByIdAsync(
                _adminId.ToString());

            Assert.NotNull(admin);

            var result = await userManager.RemoveFromRoleAsync(
                admin,
                RoleNames.SystemAdmin);

            Assert.True(
                result.Succeeded,
                string.Join(", ", result.Errors.Select(x => x.Description)));
        }

        var response = await _client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_CannotDeactivateLastActiveSystemAdmin()
    {
        var response = await _client.PatchAsJsonAsync(
            $"/api/users/{_adminId}/status",
            new SetUserStatusRequest(false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var admin = await userManager.FindByIdAsync(
            _adminId.ToString());

        Assert.NotNull(admin);
        Assert.True(admin.IsActive);
    }

    [Fact]
    public async Task SystemAdmin_CanResetAnotherUsersPassword()
    {
        const string newPassword = "NewStrongPass456!";

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByIdAsync(
                _ordinaryUserId.ToString());

            Assert.NotNull(user);
            Assert.True(await userManager.CheckPasswordAsync(
                user, "StrongPass123!"));
        }

        var response = await _client.PostAsJsonAsync(
            $"/api/users/{_ordinaryUserId}/reset-password",
            new ResetUserPasswordRequest(newPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByIdAsync(
                _ordinaryUserId.ToString());

            Assert.NotNull(user);

            Assert.False(await userManager.CheckPasswordAsync(
                user, "StrongPass123!"));

            Assert.True(await userManager.CheckPasswordAsync(
                user, newPassword));
        }
    }

    [Theory]
    [InlineData("", "StrongPass123!")]
    [InlineData("invalid-password-user", "short")]
    public async Task CreateUser_WithInvalidRequiredFields_ReturnsBadRequest(
        string userName,
        string password)
    {
        var request = new CreateUserRequest(
            userName,
            password,
            "invalid@example.com",
            null);

        var response = await _client.PostAsJsonAsync(
            "/api/users",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Fact]
    public async Task SystemAdmin_CanUpdateUserInformation()
    {
        var request = new UpdateUserRequest(
            "updated-ordinary-user",
            "updated@example.com",
            "0791234567");

        var response = await _client.PutAsJsonAsync(
            $"/api/users/{_ordinaryUserId}",
            request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updatedUser = await response.Content.ReadFromJsonAsync<UserDto>();

        Assert.NotNull(updatedUser);
        Assert.Equal("updated-ordinary-user", updatedUser.UserName);
        Assert.Equal("updated@example.com", updatedUser.Email);
        Assert.Equal("0791234567", updatedUser.PhoneNumber);
    }

    [Fact]
    public async Task UpdateUser_WithInvalidEmail_PreservesOriginalInformation()
    {
        var request = new UpdateUserRequest(
            "changed-ordinary-user",
            "not-an-email",
            "0791234567");

        var response = await _client.PutAsJsonAsync(
            $"/api/users/{_ordinaryUserId}",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByIdAsync(
            _ordinaryUserId.ToString());

        Assert.NotNull(user);
        Assert.Equal("user-test-ordinary", user.UserName);
        Assert.Equal("user-test-ordinary@example.com", user.Email);
        Assert.Null(user.PhoneNumber);
    }

    [Fact]
    public async Task UpdateUser_WithDuplicateUserName_PreservesOriginalInformation()
    {
        var request = new UpdateUserRequest(
            "user-test-admin",
            "changed@example.com",
            "0791234567");

        var response = await _client.PutAsJsonAsync(
            $"/api/users/{_ordinaryUserId}",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByIdAsync(
            _ordinaryUserId.ToString());

        Assert.NotNull(user);
        Assert.Equal("user-test-ordinary", user.UserName);
        Assert.Equal("user-test-ordinary@example.com", user.Email);
        Assert.Null(user.PhoneNumber);
    }

    private HttpClient CreateClientFor(Guid userId)
    {
        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Test-UserId",
            userId.ToString());

        return client;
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
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await userManager.CreateAsync(
            user,
            "StrongPass123!");

        Assert.True(
            result.Succeeded,
            string.Join(", ", result.Errors.Select(x => x.Description)));

        return user;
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

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(
                    "X-Test-UserId",
                    out var userIdValue))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            if (!Guid.TryParse(userIdValue.ToString(), out var userId))
            {
                return Task.FromResult(
                    AuthenticateResult.Fail("Invalid test user id."));
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, userId.ToString())
            };

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }

    private sealed class UserManagementTestFactory
        : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection;

        public UserManagementTestFactory()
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
