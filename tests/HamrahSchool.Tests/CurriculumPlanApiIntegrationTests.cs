using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamrahSchool.API.Services;
using HamrahSchool.API.Contracts.CurriculumPlans;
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

public sealed class CurriculumPlanApiIntegrationTests : IAsyncLifetime
{
    private readonly CurriculumPlanApiFactory _factory = new();
    private HttpClient _client = null!;
    private Guid _schoolId;
    private Guid _academicYearId;
    private Guid _principalId;
    private Guid _supervisorId;
    private Guid _teacherId;
    private Guid _systemAdminId;
    private Guid _subjectId;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<SchoolDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();

        var school = new School("مکتب آزمایشی API نصاب");
        var year = new AcademicYear(
            school.Id,
            "۲۰۲۶-نصاب",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
        year.Activate();
        var subject = new Subject("API-PLAN-SUBJECT", "مضمون API");
        db.AddRange(school, year, subject);
        await db.SaveChangesAsync();

        _schoolId = school.Id;
        _academicYearId = year.Id;
        _subjectId = subject.Id;

        var principal = await CreateUserAsync(userManager, "curriculum-plan-principal");
        var supervisor = await CreateUserAsync(userManager, "curriculum-plan-supervisor");
        var teacher = await CreateUserAsync(userManager, "curriculum-plan-teacher");
        var systemAdmin = await CreateUserAsync(userManager, "curriculum-plan-admin");
        _principalId = principal.Id;
        _supervisorId = supervisor.Id;
        _teacherId = teacher.Id;
        _systemAdminId = systemAdmin.Id;

        await userManager.AddToRoleAsync(systemAdmin, RoleNames.SystemAdmin);
        await AddMembershipRoleAsync(
            db, roleManager, principal.Id, school.Id, RoleNames.SchoolPrincipal);
        await AddMembershipRoleAsync(
            db, roleManager, supervisor.Id, school.Id, RoleNames.EducationSupervisor);
        await AddMembershipRoleAsync(
            db, roleManager, teacher.Id, school.Id, RoleNames.Teacher);
        await db.SaveChangesAsync();

        SetActor(_principalId);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task PrincipalManagesDraft_SupervisorApproves_AdminAndOtherRolesCannotApprove()
    {
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/curriculum-plans",
            new { Name = "نصاب سال", Reason = "ایجاد پیش‌نویس" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content
            .ReadFromJsonAsync<CurriculumPlanVersionResponse>();
        Assert.NotNull(created);
        Assert.Equal(CurriculumPlanStatus.Draft, created.Status);

        var setSubject = await _client.PutAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/grades/1/subjects",
            new { SubjectId = _subjectId, WeeklyHours = 5, Reason = "افزودن مضمون" });
        Assert.Equal(HttpStatusCode.OK, setSubject.StatusCode);

        SetActor(_teacherId);
        var teacherEdit = await _client.PutAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/grades/1/subjects",
            new { SubjectId = _subjectId, WeeklyHours = 6, Reason = "ویرایش غیرمجاز" });
        Assert.Equal(HttpStatusCode.Forbidden, teacherEdit.StatusCode);

        SetActor(_principalId);
        var submit = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/submit",
            new { Reason = "ارسال برای بررسی" });
        Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

        var principalApproval = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/approve",
            new { Reason = "تأیید غیرمجاز" });
        Assert.Equal(HttpStatusCode.Forbidden, principalApproval.StatusCode);

        SetActor(_systemAdminId);
        var adminApproval = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/approve",
            new { Reason = "تأیید اداری غیرمجاز" });
        Assert.Equal(HttpStatusCode.Forbidden, adminApproval.StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.GetAsync(
                $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/curriculum-plans"))
            .StatusCode);

        SetActor(_supervisorId);
        var approval = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/approve",
            new { Reason = "تأیید ناظر" });
        Assert.Equal(HttpStatusCode.NoContent, approval.StatusCode);

        SetActor(_principalId);
        var revisionResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/revisions",
            new { Name = "نصاب اصلاحی", Reason = "اصلاح نسخه تأییدشده" });
        Assert.Equal(HttpStatusCode.Created, revisionResponse.StatusCode);
        var revision = await revisionResponse.Content
            .ReadFromJsonAsync<CurriculumPlanVersionResponse>();
        Assert.NotNull(revision);
        Assert.Equal(2, revision.VersionNumber);

        var revisionSubmit = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{revision.Id}/submit",
            new { Reason = "ارسال نسخه اصلاحی" });
        Assert.Equal(HttpStatusCode.NoContent, revisionSubmit.StatusCode);

        SetActor(_supervisorId);
        var revisionApproval = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{revision.Id}/approve",
            new { Reason = "تأیید نسخه اصلاحی" });
        Assert.Equal(HttpStatusCode.NoContent, revisionApproval.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var plans = await db.CurriculumPlans
            .AsNoTracking()
            .Where(plan => plan.SchoolId == _schoolId &&
                plan.AcademicYearId == _academicYearId)
            .ToListAsync();
        Assert.Equal(CurriculumPlanStatus.Superseded,
            plans.Single(plan => plan.Id == created.Id).Status);
        Assert.Equal(CurriculumPlanStatus.Approved,
            plans.Single(plan => plan.Id == revision.Id).Status);

        var approvalCorrelationId = await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .Where(audit =>
                audit.PlanId == revision.Id &&
                audit.EventType == CurriculumPlanAuditEventType.Approved)
            .Select(audit => audit.CorrelationId)
            .SingleAsync();
        var correlatedEvents = await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .Where(audit => audit.CorrelationId == approvalCorrelationId)
            .ToListAsync();
        Assert.Contains(correlatedEvents, audit =>
            audit.PlanId == created.Id &&
            audit.EventType == CurriculumPlanAuditEventType.Superseded);
        Assert.Contains(correlatedEvents, audit =>
            audit.PlanId == revision.Id &&
            audit.EventType == CurriculumPlanAuditEventType.Approved);
    }

    [Fact]
    public async Task PrincipalCannotReadOrManageAnotherSchoolsCurriculumPlan()
    {
        Guid otherSchoolId;
        Guid otherAcademicYearId;
        Guid otherPlanId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var otherSchool = new School("مکتب دوم آزمایش دسترسی نصاب");
            var otherAcademicYear = new AcademicYear(
                otherSchool.Id,
                "۲۰۲۶-نصاب-مکتب-دوم",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));
            var otherPlan = new CurriculumPlan(
                otherSchool.Id,
                otherAcademicYear,
                1,
                "نصاب مکتب دوم");

            db.AddRange(otherSchool, otherAcademicYear, otherPlan);
            await db.SaveChangesAsync();

            otherSchoolId = otherSchool.Id;
            otherAcademicYearId = otherAcademicYear.Id;
            otherPlanId = otherPlan.Id;
        }

        SetActor(_principalId);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.GetAsync(
                $"/api/schools/{otherSchoolId}/academic-years/{otherAcademicYearId}/curriculum-plans"))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/curriculum-plans/{otherPlanId}"))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/curriculum-plans/{otherPlanId}/versions"))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.GetAsync($"/api/curriculum-plans/{otherPlanId}/audit-events"))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.GetAsync(
                $"/api/curriculum-plans/{otherPlanId}/grades/1/subjects"))
            .StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/schools/{otherSchoolId}/academic-years/{otherAcademicYearId}/curriculum-plans",
                new { Name = "نصاب غیرمجاز", Reason = "تلاش ایجاد از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PutAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}",
                new { Name = "تغییر غیرمجاز", Reason = "تلاش ویرایش از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PutAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/grades/1/subjects",
                new
                {
                    SubjectId = _subjectId,
                    WeeklyHours = 5,
                    Reason = "تلاش تغییر مضمون از مکتب دیگر"
                }))
            .StatusCode);
        using var deleteGradeSubjectRequest = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/curriculum-plans/{otherPlanId}/grade-subjects/{Guid.NewGuid()}")
        {
            Content = JsonContent.Create(
                new { Reason = "تلاش حذف مضمون از مکتب دیگر" })
        };
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.SendAsync(deleteGradeSubjectRequest)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/revisions",
                new { Name = "نسخه غیرمجاز", Reason = "تلاش ایجاد نسخه از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/copy-to/{otherAcademicYearId}",
                new { Name = "کپی غیرمجاز", Reason = "تلاش کپی از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/submit",
                new { Reason = "تلاش ارسال از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/approve",
                new { Reason = "تلاش تأیید از مکتب دیگر" }))
            .StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync(
                $"/api/curriculum-plans/{otherPlanId}/reject",
                new { Reason = "تلاش رد از مکتب دیگر" }))
            .StatusCode);
    }

    [Fact]
    public async Task CombinedSystemAdminAndSupervisorCanReadButCannotApproveOrReject()
    {
        SetActor(_principalId);
        var approvePlanId = await CreateSubmittedPlanAsync(
            _schoolId,
            _academicYearId,
            "نصاب برای آزمون تأیید نقش ترکیبی");

        Guid otherSchoolId;
        Guid otherAcademicYearId;
        Guid combinedUserId;
        Guid otherPrincipalId;
        using (var scope = _factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<SchoolDbContext>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
            var otherSchool = new School("مکتب دوم آزمون نقش ترکیبی");
            var otherAcademicYear = new AcademicYear(
                otherSchool.Id,
                "۲۰۲۶-نصاب-ترکیبی",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));
            otherAcademicYear.Activate();
            var otherPrincipal = await CreateUserAsync(
                userManager, $"curriculum-plan-other-principal-{Guid.NewGuid():N}");
            var combinedUser = await CreateUserAsync(
                userManager,
                $"curriculum-plan-combined-{Guid.NewGuid():N}");

            db.AddRange(otherSchool, otherAcademicYear);
            await AddMembershipRoleAsync(
                db,
                roleManager,
                otherPrincipal.Id,
                otherSchool.Id,
                RoleNames.SchoolPrincipal);
            var systemAdminRoleResult = await userManager.AddToRoleAsync(
                combinedUser, RoleNames.SystemAdmin);
            Assert.True(
                systemAdminRoleResult.Succeeded,
                string.Join(", ", systemAdminRoleResult.Errors.Select(
                    error => error.Description)));
            await AddMembershipRoleAsync(
                db,
                roleManager,
                combinedUser.Id,
                _schoolId,
                RoleNames.EducationSupervisor);
            await AddMembershipRoleAsync(
                db,
                roleManager,
                combinedUser.Id,
                otherSchool.Id,
                RoleNames.EducationSupervisor);
            await db.SaveChangesAsync();

            otherSchoolId = otherSchool.Id;
            otherAcademicYearId = otherAcademicYear.Id;
            otherPrincipalId = otherPrincipal.Id;
            combinedUserId = combinedUser.Id;
        }

        SetActor(otherPrincipalId);
        var rejectPlanId = await CreateSubmittedPlanAsync(
            otherSchoolId,
            otherAcademicYearId,
            "نصاب برای آزمون رد نقش ترکیبی");

        SetActor(combinedUserId);

        var listResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/academic-years/{_academicYearId}/curriculum-plans");
        var detailsResponse = await _client.GetAsync(
            $"/api/curriculum-plans/{approvePlanId}");
        var approveResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{approvePlanId}/approve",
            new { Reason = "تلاش نقش ترکیبی برای تأیید" });
        var rejectResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{rejectPlanId}/reject",
            new { Reason = "تلاش نقش ترکیبی برای رد" });

        Dictionary<Guid, CurriculumPlanStatus> finalStatuses;
        bool hasDecisionAudit;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            finalStatuses = await db.CurriculumPlans
                .AsNoTracking()
                .Where(plan => plan.Id == approvePlanId || plan.Id == rejectPlanId)
                .ToDictionaryAsync(plan => plan.Id, plan => plan.Status);
            hasDecisionAudit = await db.CurriculumPlanAuditEvents
                .AsNoTracking()
                .Where(audit =>
                    (audit.PlanId == approvePlanId || audit.PlanId == rejectPlanId) &&
                    (audit.EventType == CurriculumPlanAuditEventType.Approved ||
                     audit.EventType == CurriculumPlanAuditEventType.Rejected))
                .AnyAsync();
        }

        var failures = new List<string>();
        AddFailureIfUnexpectedStatus(
            failures, "SystemAdmin list read", HttpStatusCode.OK, listResponse.StatusCode);
        AddFailureIfUnexpectedStatus(
            failures, "SystemAdmin plan detail read", HttpStatusCode.OK, detailsResponse.StatusCode);
        AddFailureIfUnexpectedStatus(
            failures, "Combined-role approval", HttpStatusCode.Forbidden, approveResponse.StatusCode);
        AddFailureIfUnexpectedStatus(
            failures, "Combined-role rejection", HttpStatusCode.Forbidden, rejectResponse.StatusCode);
        if (finalStatuses.GetValueOrDefault(approvePlanId) != CurriculumPlanStatus.Submitted)
            failures.Add($"Approval target final status: {finalStatuses.GetValueOrDefault(approvePlanId)}");
        if (finalStatuses.GetValueOrDefault(rejectPlanId) != CurriculumPlanStatus.Submitted)
            failures.Add($"Rejection target final status: {finalStatuses.GetValueOrDefault(rejectPlanId)}");
        if (hasDecisionAudit)
            failures.Add("An approval/rejection Audit event was recorded.");

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public async Task EducationSupervisorRejectsSubmittedPlanAndRecordsReasonAndAudit()
    {
        SetActor(_principalId);
        var planId = await CreateSubmittedPlanAsync(
            _schoolId,
            _academicYearId,
            "نصاب برای رد مجاز");
        var correlationId = Guid.NewGuid();
        const string rejectionReason = "محتوای نصاب نیازمند اصلاح است";

        SetActor(_supervisorId);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/curriculum-plans/{planId}/reject")
        {
            Content = JsonContent.Create(new { Reason = rejectionReason })
        };
        request.Headers.Add("X-Correlation-ID", correlationId.ToString());
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var plan = await db.CurriculumPlans
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == planId);
        var rejectionAudit = await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .SingleAsync(audit =>
                audit.PlanId == planId &&
                audit.EventType == CurriculumPlanAuditEventType.Rejected);

        Assert.Equal(CurriculumPlanStatus.Rejected, plan.Status);
        Assert.Equal(_supervisorId, rejectionAudit.ActorId);
        Assert.Equal(CurriculumPlanAuditEventType.Rejected, rejectionAudit.EventType);
        Assert.Equal(CurriculumPlanStatus.Submitted, rejectionAudit.FromStatus);
        Assert.Equal(CurriculumPlanStatus.Rejected, rejectionAudit.ToStatus);
        Assert.Equal(rejectionReason, rejectionAudit.Reason);
        Assert.Equal(correlationId, rejectionAudit.CorrelationId);
    }

    [Fact]
    public async Task RejectRequiresNonWhitespaceReasonAndDoesNotChangePlanOrAudit()
    {
        SetActor(_principalId);
        var planId = await CreateSubmittedPlanAsync(
            _schoolId,
            _academicYearId,
            "نصاب برای اعتبارسنجی علت رد");
        SetActor(_supervisorId);

        var missingReasonResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{planId}/reject",
            new { });
        var whitespaceReasonResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{planId}/reject",
            new { Reason = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, missingReasonResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, whitespaceReasonResponse.StatusCode);
        await AssertPlansRemainSubmittedWithoutRejectionAuditAsync(planId);
    }

    [Fact]
    public async Task SchoolPrincipalAndSystemAdminCannotRejectSubmittedPlans()
    {
        SetActor(_principalId);
        var principalTargetId = await CreateSubmittedPlanAsync(
            _schoolId,
            _academicYearId,
            "نصاب برای منع رد مدیر مکتب");

        SetActor(_principalId);
        var principalResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{principalTargetId}/reject",
            new { Reason = "رد غیرمجاز توسط مدیر مکتب" });

        SetActor(_systemAdminId);
        var adminResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{principalTargetId}/reject",
            new { Reason = "رد غیرمجاز توسط مدیر سیستم" });

        Assert.Equal(HttpStatusCode.Forbidden, principalResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminResponse.StatusCode);
        await AssertPlansRemainSubmittedWithoutRejectionAuditAsync(principalTargetId);
    }

    private void SetActor(Guid userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-UserId");
        _client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
    }

    private async Task<Guid> CreateSubmittedPlanAsync(
        Guid schoolId,
        Guid academicYearId,
        string name)
    {
        var createResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{schoolId}/academic-years/{academicYearId}/curriculum-plans",
            new { Name = name, Reason = "ایجاد پیش‌نویس آزمایشی" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content
            .ReadFromJsonAsync<CurriculumPlanVersionResponse>();
        Assert.NotNull(created);

        var submitResponse = await _client.PostAsJsonAsync(
            $"/api/curriculum-plans/{created.Id}/submit",
            new { Reason = "ارسال برای بررسی" });
        Assert.Equal(HttpStatusCode.NoContent, submitResponse.StatusCode);
        return created.Id;
    }

    private async Task AssertPlansRemainSubmittedWithoutRejectionAuditAsync(
        params Guid[] planIds)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var statuses = await db.CurriculumPlans
            .AsNoTracking()
            .Where(plan => planIds.Contains(plan.Id))
            .ToDictionaryAsync(plan => plan.Id, plan => plan.Status);
        var rejectedAuditCount = await db.CurriculumPlanAuditEvents
            .AsNoTracking()
            .CountAsync(audit =>
                planIds.Contains(audit.PlanId) &&
                audit.EventType == CurriculumPlanAuditEventType.Rejected);

        Assert.Equal(planIds.Length, statuses.Count);
        Assert.All(planIds, planId =>
            Assert.Equal(CurriculumPlanStatus.Submitted, statuses[planId]));
        Assert.Equal(0, rejectedAuditCount);
    }

    private static void AddFailureIfUnexpectedStatus(
        ICollection<string> failures,
        string operation,
        HttpStatusCode expected,
        HttpStatusCode actual)
    {
        if (actual != expected)
            failures.Add($"{operation}: expected {expected}, got {actual}");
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
        Assert.True(
            result.Succeeded,
            string.Join(", ", result.Errors.Select(error => error.Description)));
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

    private sealed class CurriculumPlanApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public CurriculumPlanApiFactory()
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
                services.AddDbContext<SchoolDbContext>(options =>
                    options.UseSqlite(_connection));
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "Test";
                    options.DefaultChallengeScheme = "Test";
                    options.DefaultScheme = "Test";
                }).AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(
                    "Test", _ => { });

                var automation = services.FirstOrDefault(descriptor =>
                    descriptor.ServiceType == typeof(IHostedService) &&
                    descriptor.ImplementationType ==
                    typeof(AcademicYearAutomationService));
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
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                Scheme.Name);
            var ticket = new AuthenticationTicket(
                new ClaimsPrincipal(identity), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
