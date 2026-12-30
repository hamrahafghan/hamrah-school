using HamrahSchool.API.Middleware;
using HamrahSchool.API.Authorization;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Services;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using HamrahSchool.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API;

public static class ApiApplication
{
    public static async Task<WebApplication> BuildAsync(
        string[] args,
        Action<WebApplicationBuilder>? configureBuilder = null,
        bool applyMigrations = false,
        bool enableHttpsRedirection = true)
    {
        var builder = WebApplication.CreateBuilder(args);

        configureBuilder?.Invoke(builder);

        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(ApiApplication).Assembly);

        builder.Services
            .AddIdentityApiEndpoints<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<SchoolDbContext>();

        var useSecureCookies =
            builder.Configuration.GetValue<bool?>("Authentication:UseSecureCookies") ?? true;

        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "HamrahSchool.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = useSecureCookies
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;

            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;

            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = 401;
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = 403;
                return Task.CompletedTask;
            };
        });


        builder.Services.Configure<IdentityOptions>(options =>
        {
            // Password policy
            options.Password.RequiredLength = 10;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;

            // Account lockout policy
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan =
                TimeSpan.FromMinutes(15);
        });

        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("SystemAdminOnly", policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new SystemAdminRequirement());
            });

            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        builder.Services.AddScoped<
            IAuthorizationHandler,
            SystemAdminAuthorizationHandler>();

        builder.Services.AddScoped<TeacherService>();
        builder.Services.AddScoped<TeacherTeachingService>();
        builder.Services.AddScoped<TeacherEducationService>();
        builder.Services.AddScoped<SubjectMarkSheetService>();
        builder.Services.AddScoped<SubjectMarkSheetAccessService>();
        builder.Services.AddScoped<CurriculumManagementService>();
        builder.Services.AddScoped<
            ICurriculumPlanManagementService,
            CurriculumPlanManagementService>();
        builder.Services.AddScoped<SchoolMembershipService>();
        builder.Services.AddScoped<UserManagementService>();
        builder.Services.AddScoped<SchoolAccessService>();
        builder.Services.AddScoped<AcademicYearProcessor>();

        builder.Services.AddHostedService<AcademicYearAutomationService>();

        builder.Services.AddOpenApi();

        var configuredConnectionString =
            builder.Configuration.GetConnectionString("SchoolDatabase")
            ?? throw new InvalidOperationException(
                "SchoolDatabase connection string is missing.");

        var sqliteConnection =
            new SqliteConnectionStringBuilder(
                configuredConnectionString);

        if (!Path.IsPathRooted(sqliteConnection.DataSource))
        {
            sqliteConnection.DataSource = Path.Combine(
                builder.Environment.ContentRootPath,
                sqliteConnection.DataSource);
        }

        var databaseDirectory = Path.GetDirectoryName(
            Path.GetFullPath(sqliteConnection.DataSource));

        if (!string.IsNullOrWhiteSpace(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }

        builder.Services.AddDbContext<SchoolDbContext>(options =>
            options.UseSqlite(sqliteConnection.ConnectionString));

        var app = builder.Build();

        if (applyMigrations)
        {
            using var migrationScope =
                app.Services.CreateScope();

            var db = migrationScope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            await db.Database.MigrateAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;

            var roleManager =
                services.GetRequiredService<
                    RoleManager<ApplicationRole>>();

            await RoleSeeder.SeedAsync(roleManager);

            var db =
                services.GetRequiredService<SchoolDbContext>();

            await SchoolDataSeeder.SeedAsync(db);
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseMiddleware<SqliteConstraintExceptionMiddleware>();

        if (enableHttpsRedirection)
        {
            app.UseHttpsRedirection();
        }

        app.UseAuthentication();
        app.UseMiddleware<ActiveUserMiddleware>();
        app.UseAuthorization();

        app.MapControllers();

        return app;
    }

    public static async Task RunAsync(string[] args)
    {
        var app = await BuildAsync(args);
        await app.RunAsync();
    }
}
