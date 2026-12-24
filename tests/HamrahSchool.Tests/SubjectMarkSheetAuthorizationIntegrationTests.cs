using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamrahSchool.API.Controllers;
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

public sealed class SubjectMarkSheetAuthorizationIntegrationTests : IAsyncLifetime
{
    private readonly MarkSheetAuthorizationFactory _factory = new();
    private HttpClient _client = null!;

    private Guid _schoolA;
    private Guid _schoolB;
    private Guid _yearA;
    private Guid _yearB;
    private Guid _sectionA;
    private Guid _sectionB;
    private Guid _gradeSubjectA;
    private Guid _gradeSubjectB;
    private Guid _teacherA;
    private Guid _teacherB;
    private Guid _principal;
    private Guid _headTeacher;
    private Guid _teachingDirector;
    private Guid _supervisor;
    private Guid _assignedTeacherUser;
    private Guid _unassignedTeacherUser;
    private Guid _otherSchoolTeacherUser;
    private Guid _systemAdmin;
    private Guid _sheetA;
    private Guid _entryA;
    private Guid _sheetB;
    private Guid _entryB;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<SchoolDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<ApplicationRole>>();

        var schoolA = new School("مکتب نمرات الف");
        var schoolB = new School("مکتب نمرات ب");
        db.Schools.AddRange(schoolA, schoolB);

        var yearA = CreateActiveYear(schoolA.Id, "نمرات-۱۴۰۵-الف");
        var yearB = CreateActiveYear(schoolB.Id, "نمرات-۱۴۰۵-ب");
        db.AcademicYears.AddRange(yearA, yearB);

        var grade = await db.Grades.FirstAsync(x => x.GradeNumber == 7);
        var sectionA = new ClassSection(yearA.Id, grade.Id, "الف");
        var sectionB = new ClassSection(yearB.Id, grade.Id, "ب");
        db.ClassSections.AddRange(sectionA, sectionB);

        var curriculumA = new CurriculumPlan("نصاب نمرات الف", yearA.Name);
        var curriculumB = new CurriculumPlan("نصاب نمرات ب", yearB.Name);
        curriculumA.ApproveAndActivate();
        curriculumB.ApproveAndActivate();
        var subjectA = new Subject("MARK-A", "مضمون الف");
        var subjectB = new Subject("MARK-B", "مضمون ب");
        db.CurriculumPlans.AddRange(curriculumA, curriculumB);
        db.Subjects.AddRange(subjectA, subjectB);
        await db.SaveChangesAsync();

        var gradeSubjectA = new GradeSubject(curriculumA.Id, subjectA.Id, 7, 4);
        var gradeSubjectB = new GradeSubject(curriculumB.Id, subjectB.Id, 7, 4);
        var teacherA = CreateTeacher(schoolA.Id, "T-MARK-A");
        var teacherB = CreateTeacher(schoolB.Id, "T-MARK-B");
        db.GradeSubjects.AddRange(gradeSubjectA, gradeSubjectB);
        db.Teachers.AddRange(teacherA, teacherB);
        await db.SaveChangesAsync();

        db.TeacherAssignments.AddRange(
            new TeacherAssignment(yearA.Id, sectionA.Id, gradeSubjectA.Id, teacherA.Id),
            new TeacherAssignment(yearB.Id, sectionB.Id, gradeSubjectB.Id, teacherB.Id));
        await CreateEnrollmentAsync(db, schoolA.Id, yearA.Id, sectionA.Id, "شاگرد الف", "A-1");
        await CreateEnrollmentAsync(db, schoolB.Id, yearB.Id, sectionB.Id, "شاگرد ب", "B-1");
        await db.SaveChangesAsync();

        _schoolA = schoolA.Id;
        _schoolB = schoolB.Id;
        _yearA = yearA.Id;
        _yearB = yearB.Id;
        _sectionA = sectionA.Id;
        _sectionB = sectionB.Id;
        _gradeSubjectA = gradeSubjectA.Id;
        _gradeSubjectB = gradeSubjectB.Id;
        _teacherA = teacherA.Id;
        _teacherB = teacherB.Id;

        _principal = (await CreateUserAsync(users, "marks-principal")).Id;
        _headTeacher = (await CreateUserAsync(users, "marks-headteacher")).Id;
        _teachingDirector = (await CreateUserAsync(users, "marks-director")).Id;
        _supervisor = (await CreateUserAsync(users, "marks-supervisor")).Id;
        _assignedTeacherUser = (await CreateUserAsync(users, "marks-assigned-teacher")).Id;
        _unassignedTeacherUser = (await CreateUserAsync(users, "marks-unassigned-teacher")).Id;
        _otherSchoolTeacherUser = (await CreateUserAsync(users, "marks-other-school-teacher")).Id;
        var admin = await CreateUserAsync(users, "marks-system-admin");
        _systemAdmin = admin.Id;
        Assert.True((await users.AddToRoleAsync(admin, RoleNames.SystemAdmin)).Succeeded);

        await AddMembershipRoleAsync(db, roles, _principal, schoolA.Id, RoleNames.SchoolPrincipal);
        await AddMembershipRoleAsync(db, roles, _headTeacher, schoolA.Id, RoleNames.HeadTeacher);
        await AddMembershipRoleAsync(db, roles, _teachingDirector, schoolA.Id, RoleNames.TeachingDirector);
        await AddMembershipRoleAsync(db, roles, _supervisor, schoolA.Id, RoleNames.EducationSupervisor);
        await AddMembershipRoleAsync(db, roles, _assignedTeacherUser, schoolA.Id, RoleNames.Teacher, teacherA.Id);
        await AddMembershipRoleAsync(db, roles, _unassignedTeacherUser, schoolA.Id, RoleNames.Teacher);
        await AddMembershipRoleAsync(db, roles, _otherSchoolTeacherUser, schoolB.Id, RoleNames.Teacher, teacherB.Id);
        await db.SaveChangesAsync();

        var markService = services.GetRequiredService<SubjectMarkSheetService>();
        var sheetA = await markService.CreateAsync(
            yearA.Id, sectionA.Id, gradeSubjectA.Id, teacherA.Id,
            MarkSheetPeriod.MidYear, 20, 10, 5, 5);
        var sheetB = await markService.CreateAsync(
            yearB.Id, sectionB.Id, gradeSubjectB.Id, teacherB.Id,
            MarkSheetPeriod.MidYear, 20, 10, 5, 5);
        _sheetA = sheetA.Id;
        _sheetB = sheetB.Id;
        _entryA = await db.SubjectMarkSheetEntries
            .Where(x => x.SubjectMarkSheetId == sheetA.Id)
            .Select(x => x.Id)
            .FirstAsync();
        _entryB = await db.SubjectMarkSheetEntries
            .Where(x => x.SubjectMarkSheetId == sheetB.Id)
            .Select(x => x.Id)
            .FirstAsync();

        SetActor(_assignedTeacherUser);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task AssignedTeacher_CanViewAndEditOwnAssignment_AndCreateItsMarkSheet()
    {
        var ownSheet = await GetSheetAsync(_yearA, _sectionA, _sheetA);
        Assert.Equal(HttpStatusCode.OK, ownSheet.StatusCode);

        var entries = await _client.GetFromJsonAsync<List<SubjectMarkSheetEntryResponse>>(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets/{_sheetA}/entries");
        Assert.NotNull(entries);
        Assert.Contains(entries, item => item.Id == _entryA);

        var update = await UpdateEntryAsync(_yearA, _sectionA, _sheetA, _entryA, 18);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var create = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
            CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
    }

    [Fact]
    public async Task AssignedTeacher_CannotUseForeignOrUnassignedIds()
    {
        var foreignSheet = await GetSheetAsync(_yearB, _sectionB, _sheetB);
        var foreignUpdate = await UpdateEntryAsync(_yearB, _sectionB, _sheetB, _entryB, 17);
        var crossSchoolCreate = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearB}/sections/{_sectionB}/mark-sheets",
            CreateSheetRequest(_gradeSubjectB, _teacherB, MarkSheetPeriod.Annual));

        Assert.Equal(HttpStatusCode.Forbidden, foreignSheet.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossSchoolCreate.StatusCode);

        SetActor(_unassignedTeacherUser);
        var unassignedView = await GetSheetAsync(_yearA, _sectionA, _sheetA);
        var unassignedEdit = await UpdateEntryAsync(_yearA, _sectionA, _sheetA, _entryA, 16);
        var unassignedCreate = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
            CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));

        Assert.Equal(HttpStatusCode.Forbidden, unassignedView.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedEdit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedCreate.StatusCode);

        SetActor(_otherSchoolTeacherUser);
        Assert.Equal(HttpStatusCode.OK,
            (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
    }

    [Fact]
    public async Task SchoolRoles_ViewOnlyExceptSupervisor_AndCannotCrossSchools()
    {
        foreach (var actor in new[] { _principal, _headTeacher, _teachingDirector })
        {
            SetActor(actor);
            Assert.Equal(HttpStatusCode.OK, (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await UpdateEntryAsync(_yearA, _sectionA, _sheetA, _entryA, 15)).StatusCode);
            var deniedCreate = await _client.PostAsJsonAsync(
                $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
                CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));
            Assert.Equal(HttpStatusCode.Forbidden, deniedCreate.StatusCode);
        }

        SetActor(_supervisor);
        Assert.Equal(HttpStatusCode.OK, (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await UpdateEntryAsync(_yearA, _sectionA, _sheetA, _entryA, 14)).StatusCode);
        var supervisorCreate = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
            CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, supervisorCreate.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_CanManageAcrossSchools_AndRouteIdsCannotBeMixed()
    {
        SetActor(_systemAdmin);
        Assert.Equal(HttpStatusCode.OK, (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await UpdateEntryAsync(_yearB, _sectionB, _sheetB, _entryB, 19)).StatusCode);
        var adminCreate = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearB}/sections/{_sectionB}/mark-sheets",
            CreateSheetRequest(_gradeSubjectB, _teacherB, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Created, adminCreate.StatusCode);

        SetActor(_assignedTeacherUser);
        var wrongYear = await GetSheetAsync(_yearB, _sectionA, _sheetA);
        var wrongSection = await GetSheetAsync(_yearA, _sectionB, _sheetA);
        var foreignEntry = await UpdateEntryAsync(_yearA, _sectionA, _sheetA, _entryB, 13);

        Assert.Equal(HttpStatusCode.NotFound, wrongYear.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongSection.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignEntry.StatusCode);
    }

    [Fact]
    public async Task InactiveMembershipRoleAccountAndAssignment_AreDeniedWithoutCrossSchoolAccess()
    {
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<SchoolDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();

        var membership = await db.SchoolUserMemberships
            .FirstAsync(x => x.UserId == _assignedTeacherUser && x.SchoolId == _schoolA);
        var role = await db.MembershipRoles.FirstAsync(x => x.MembershipId == membership.Id);
        var assignment = await db.TeacherAssignments.FirstAsync(x =>
            x.TeacherId == _teacherA && x.AcademicYearId == _yearA &&
            x.ClassSectionId == _sectionA && x.GradeSubjectId == _gradeSubjectA);
        var user = await users.FindByIdAsync(_assignedTeacherUser.ToString());
        Assert.NotNull(user);

        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);

        membership.IsActive = true;
        role.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);

        role.IsActive = true;
        assignment.Deactivate();
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
        var inactiveAssignmentCreate = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
            CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, inactiveAssignmentCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);

        user.IsActive = false;
        await users.UpdateAsync(user);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await GetSheetAsync(_yearA, _sectionA, _sheetA)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await GetSheetAsync(_yearB, _sectionB, _sheetB)).StatusCode);
    }

    [Fact]
    public async Task TeacherAssignmentMustMatchSchoolYearSectionAndSubject()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        // The other school has a valid assignment, but it belongs to its own teacher and actor.
        var wrongSchool = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearB}/sections/{_sectionB}/mark-sheets",
            CreateSheetRequest(_gradeSubjectB, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, wrongSchool.StatusCode);

        // Existing school, year and subject assignment does not authorize another class.
        var grade = await db.Grades.FirstAsync(x => x.GradeNumber == 7);
        var otherSection = new ClassSection(_yearA, grade.Id, "تست صنف دیگر");
        db.ClassSections.Add(otherSection);
        await db.SaveChangesAsync();
        var wrongSection = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{otherSection.Id}/mark-sheets",
            CreateSheetRequest(_gradeSubjectA, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, wrongSection.StatusCode);

        // Existing class and year assignment does not authorize another subject.
        var curriculumId = await db.GradeSubjects.Where(x => x.Id == _gradeSubjectA)
            .Select(x => x.CurriculumPlanId).SingleAsync();
        var otherSubject = new Subject("MARK-A-OTHER", "مضمون آزمایشی دیگر");
        db.Subjects.Add(otherSubject);
        await db.SaveChangesAsync();
        var otherGradeSubject = new GradeSubject(curriculumId, otherSubject.Id, 7, 4);
        db.GradeSubjects.Add(otherGradeSubject);
        await db.SaveChangesAsync();
        var wrongSubject = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearA}/sections/{_sectionA}/mark-sheets",
            CreateSheetRequest(otherGradeSubject.Id, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, wrongSubject.StatusCode);

        // A valid assignment for another year does not grant access to this year.
        var wrongYear = await _client.PostAsJsonAsync(
            $"/api/academic-years/{_yearB}/sections/{_sectionB}/mark-sheets",
            CreateSheetRequest(_gradeSubjectB, _teacherA, MarkSheetPeriod.Annual));
        Assert.Equal(HttpStatusCode.Forbidden, wrongYear.StatusCode);
    }

    private Task<HttpResponseMessage> GetSheetAsync(Guid yearId, Guid sectionId, Guid sheetId) =>
        _client.GetAsync($"/api/academic-years/{yearId}/sections/{sectionId}/mark-sheets/{sheetId}");

    private Task<HttpResponseMessage> UpdateEntryAsync(
        Guid yearId,
        Guid sectionId,
        Guid sheetId,
        Guid entryId,
        int writtenMark) =>
        _client.PutAsJsonAsync(
            $"/api/academic-years/{yearId}/sections/{sectionId}/mark-sheets/{sheetId}/entries/{entryId}",
            new UpdateSubjectMarkSheetEntryRequest(writtenMark, 0, 0, 0));

    private void SetActor(Guid userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-UserId");
        _client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
    }

    private static AcademicYear CreateActiveYear(Guid schoolId, string name)
    {
        var year = new AcademicYear(
            schoolId,
            name,
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
        year.Activate();
        return year;
    }

    private static Teacher CreateTeacher(Guid schoolId, string number) =>
        new(schoolId, number, "استاد", number, "نام پدر", TeacherGender.Male);

    private static CreateSubjectMarkSheetRequest CreateSheetRequest(
        Guid gradeSubjectId,
        Guid teacherId,
        MarkSheetPeriod period) =>
        new(gradeSubjectId, teacherId, period, 30, 15, 10, 5);

    private static async Task CreateEnrollmentAsync(
        SchoolDbContext db,
        Guid schoolId,
        Guid academicYearId,
        Guid sectionId,
        string name,
        string number)
    {
        var student = new Student(name, "نام پدر");
        db.Students.Add(student);
        await db.SaveChangesAsync();
        var record = new StudentSchoolRecord(
            student.Id, schoolId, number, null, new DateOnly(2026, 3, 21));
        db.StudentSchoolRecords.Add(record);
        await db.SaveChangesAsync();
        db.StudentEnrollments.Add(new StudentEnrollment(
            record.Id, academicYearId, sectionId));
    }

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
        string roleName,
        Guid? teacherId = null)
    {
        var role = await roles.FindByNameAsync(roleName);
        Assert.NotNull(role);
        var membership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(), UserId = userId, SchoolId = schoolId,
            TeacherId = teacherId, IsActive = true, CreatedAt = DateTime.UtcNow
        };
        db.SchoolUserMemberships.Add(membership);
        db.MembershipRoles.Add(new MembershipRole
        {
            Id = Guid.NewGuid(), MembershipId = membership.Id, RoleId = role.Id,
            AssignedAtUtc = DateTime.UtcNow, IsActive = true
        });
    }

    private sealed class MarkSheetAuthorizationFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public MarkSheetAuthorizationFactory()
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
