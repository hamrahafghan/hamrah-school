using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
using Microsoft.Extensions.Hosting;
using HamrahSchool.Infrastructure.Identity;

namespace HamrahSchool.Tests;

public sealed class StudentApiIntegrationTests : IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory = new();

    private HttpClient _client = null!;
    private Guid _schoolId;
    private Guid _classSectionId;

public async Task InitializeAsync()
{
    _client = _factory.CreateClient();

    using var scope = _factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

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
    db.Schools.Add(school);

    await db.SaveChangesAsync();

    _schoolId = school.Id;

        await AddSchoolPrincipalMembershipAsync(_schoolId);

    var academicYear = new AcademicYear(
        school.Id,
        "۱۴۰۵",
        new DateOnly(2026, 3, 21),
        new DateOnly(2027, 3, 20));

    academicYear.Activate();

    var grade = await db.Grades.FirstAsync();

    var classSection = new ClassSection(
        academicYear.Id,
        grade.Id,
        "الف");

    db.AcademicYears.Add(academicYear);
    db.ClassSections.Add(classSection);

    await db.SaveChangesAsync();

    _classSectionId = classSection.Id;
}

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task CreateStudent_ShouldCreateStudentRecordAndEnrollment()
    {
        var request = new
        {
            name = "احمد",
            fatherName = "محمود",
            classSectionId = _classSectionId,
            foundationNumber = "۱۰۰۱"
        };

        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var studentId = await ReadStudentIdAsync(response);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        Assert.Equal(1, await db.Students.CountAsync());
        Assert.Equal(1, await db.StudentSchoolRecords.CountAsync());
        Assert.Equal(1, await db.StudentEnrollments.CountAsync());

        var schoolRecord = await db.StudentSchoolRecords.SingleAsync();

        Assert.Equal(studentId, schoolRecord.StudentId);
        Assert.Equal(_schoolId, schoolRecord.SchoolId);
        Assert.Equal("STD-0001", schoolRecord.StudentNumber);
        Assert.Equal("۱۰۰۱", schoolRecord.FoundationNumber);
    }

    [Fact]
    public async Task CreateStudentAgainInSameAcademicYear_ShouldReturnConflict()
    {
        var studentId = await CreateStudentAsync();

        var duplicateRequest = new
        {
            studentId,
            classSectionId = _classSectionId
        };

        var duplicateResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            duplicateRequest);

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        Assert.Equal(1, await db.Students.CountAsync());
        Assert.Equal(1, await db.StudentSchoolRecords.CountAsync());
        Assert.Equal(1, await db.StudentEnrollments.CountAsync());
    }

    [Fact]
    public async Task ExistingStudentInSameSchool_NextYear_ShouldKeepSameRecord()
    {
        var studentId = await CreateStudentAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var originalRecord = await db.StudentSchoolRecords
            .SingleAsync(r => r.StudentId == studentId);

        var originalRecordId = originalRecord.Id;
        var originalStudentNumber = originalRecord.StudentNumber;

        var nextSectionId = await CreateNextAcademicYearSectionAsync(
            db,
            _schoolId);

        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                studentId,
                classSectionId = nextSectionId
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        var record = await verifyDb.StudentSchoolRecords
            .SingleAsync(r => r.StudentId == studentId);

        Assert.Equal(originalRecordId, record.Id);
        Assert.Equal(originalStudentNumber, record.StudentNumber);
        Assert.Equal(1, await verifyDb.Students.CountAsync());
        Assert.Equal(1, await verifyDb.StudentSchoolRecords.CountAsync());
        Assert.Equal(2, await verifyDb.StudentEnrollments.CountAsync());
    }


    [Fact]
    public async Task UpdateStudentInOneSchool_ShouldPreserveOtherSchoolRecord()
    {
        var studentId = await CreateStudentAsync();

        Guid secondSchoolId;
        Guid secondSectionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var secondSchool = new School("مکتب دوم آزمایشی");
            db.Schools.Add(secondSchool);
            await db.SaveChangesAsync();

            secondSchoolId = secondSchool.Id;

            await AddSchoolPrincipalMembershipAsync(secondSchoolId);

            var year = new AcademicYear(
                secondSchoolId,
                "۱۴۰۵",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            year.Activate();

            var grade = await db.Grades.FirstAsync();

            var section = new ClassSection(year.Id, grade.Id, "الف");

            db.AcademicYears.Add(year);
            db.ClassSections.Add(section);

            await db.SaveChangesAsync();

            secondSectionId = section.Id;
        }

        var secondSchoolResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{secondSchoolId}/students",
            new
            {
                studentId,
                classSectionId = secondSectionId,
                foundationNumber = "۲۰۰۱"
            });

        Assert.Equal(HttpStatusCode.Created, secondSchoolResponse.StatusCode);

        var updateResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            new
            {
                name = "احمد ویرایش‌شده",
                fatherName = "محمود ویرایش‌شده",
                grandfatherName = "عبدالله",
                motherName = "فاطمه",
                birthDate = "2012-05-10",
                birthYear = "۱۳۹۱",
                birthPlace = "هرات",
                province = "هرات",
                district = "انجیل",
                village = "قریه نمونه",
                gender = "Male",
                nationality = "افغان",
                religion = "اسلام",
                fatherOccupation = "معلم",
                fatherEducationLevel = "لیسانس",
                motherTongue = "دری",
                fatherTongue = "دری",
                studentTazkiraNumber = "۱۲۳۴۵",
                fatherTazkiraNumber = "۶۷۸۹۰",
                guardianName = "محمود",
                guardianPhone = "۰۷۰۰۰۰۰۰۰۰",
                currentAddress = "هرات",
                permanentAddress = "انجیل",
                healthStatus = "سالم",
                photoPath = "students/ahmad.jpg",
                foundationNumber = "۳۰۰۱"
            });

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);

        var historyResponse = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        historyResponse.EnsureSuccessStatusCode();

        var json = await historyResponse.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        var root = document.RootElement;

        // هویت مشترک شاگرد نباید با درخواست یک مکتب تغییر کند.
        Assert.Equal("احمد", root.GetProperty("name").GetString());
        Assert.Equal("محمود", root.GetProperty("fatherName").GetString());

        var records = root.GetProperty("schoolRecords")
            .EnumerateArray()
            .ToList();

        Assert.Equal(2, records.Count);

        var firstRecord = records.Single(
            r => r.GetProperty("schoolId").GetGuid() == _schoolId);

        var secondRecord = records.Single(
            r => r.GetProperty("schoolId").GetGuid() == secondSchoolId);

        Assert.Equal(
            "۱۰۰۱",
            firstRecord.GetProperty("foundationNumber").GetString());

        Assert.Equal(
            "۲۰۰۱",
            secondRecord.GetProperty("foundationNumber").GetString());
    }

    [Fact]
    public async Task ExistingStudentInAnotherSchool_ShouldCreateSeparateSchoolRecord()
    {
        var studentId = await CreateStudentAsync();

        Guid secondSchoolId;
        Guid secondSectionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var secondSchool = new School("مکتب دوم آزمایشی");
            db.Schools.Add(secondSchool);
            await db.SaveChangesAsync();

            secondSchoolId = secondSchool.Id;

            await AddSchoolPrincipalMembershipAsync(secondSchoolId);

            var year = new AcademicYear(
                secondSchoolId,
                "۱۴۰۵",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            year.Activate();

            var grade = await db.Grades.FirstAsync();

            var section = new ClassSection(
                year.Id,
                grade.Id,
                "الف");

            db.AcademicYears.Add(year);
            db.ClassSections.Add(section);

            await db.SaveChangesAsync();

            secondSectionId = section.Id;
        }

        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{secondSchoolId}/students",
            new
            {
                studentId,
                classSectionId = secondSectionId,
                foundationNumber = "۲۰۰۱"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        var records = await verifyDb.StudentSchoolRecords
            .Where(r => r.StudentId == studentId)
            .OrderBy(r => r.SchoolId)
            .ToListAsync();

        Assert.Equal(2, records.Count);
        Assert.Equal(1, await verifyDb.Students.CountAsync());
        Assert.Equal(2, await verifyDb.StudentEnrollments.CountAsync());

        var secondRecord = records.Single(r => r.SchoolId == secondSchoolId);

        Assert.Equal("STD-0001", secondRecord.StudentNumber);
        Assert.Equal("۲۰۰۱", secondRecord.FoundationNumber);
    }

    [Theory]
    [InlineData(StudentSchoolRecordStatus.Graduated)]
    [InlineData(StudentSchoolRecordStatus.Dismissed)]
    public async Task GraduatedOrDismissedRecord_ShouldRejectNewEnrollment(
        StudentSchoolRecordStatus status)
    {
        var studentId = await CreateStudentAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var record = await db.StudentSchoolRecords
                .SingleAsync(r => r.StudentId == studentId);

            if (status == StudentSchoolRecordStatus.Dismissed)
            {
                record.ChangeStatus(StudentSchoolRecordStatus.Absent);
                record.ChangeStatus(StudentSchoolRecordStatus.Dismissed);
            }
            else
            {
                record.ChangeStatus(status);
            }

            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                studentId,
                classSectionId = _classSectionId
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        Assert.Equal(1, await verifyDb.Students.CountAsync());
        Assert.Equal(1, await verifyDb.StudentSchoolRecords.CountAsync());
        Assert.Equal(1, await verifyDb.StudentEnrollments.CountAsync());

        var recordAfterRequest = await verifyDb.StudentSchoolRecords
            .SingleAsync(r => r.StudentId == studentId);

        Assert.Equal(status, recordAfterRequest.Status);
    }

    [Fact]
    public async Task AbsentStudentReturningNextYear_ShouldReuseAndReactivateRecord()
    {
        var studentId = await CreateStudentAsync();

        Guid originalRecordId;
        string originalStudentNumber;
        Guid nextSectionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var record = await db.StudentSchoolRecords
                .SingleAsync(r => r.StudentId == studentId);

            originalRecordId = record.Id;
            originalStudentNumber = record.StudentNumber;

            var existingStudent = await db.Students
                .SingleAsync(s => s.Id == studentId);

            existingStudent.UpdateCloseRelatives(
                "برادر قبلی",
                "کاکای قبلی",
                "مامای قبلی",
                "پسر کاکای قبلی",
                "پسر مامای قبلی");

            record.ChangeStatus(StudentSchoolRecordStatus.Absent);
            await db.SaveChangesAsync();

            nextSectionId = await CreateNextAcademicYearSectionAsync(
                db,
                _schoolId);
        }

        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                studentId,
                classSectionId = nextSectionId
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        var recordAfterReturn = await verifyDb.StudentSchoolRecords
            .SingleAsync(r => r.StudentId == studentId);

        Assert.Equal(originalRecordId, recordAfterReturn.Id);
        Assert.Equal(originalStudentNumber, recordAfterReturn.StudentNumber);
        Assert.Equal(StudentSchoolRecordStatus.Active, recordAfterReturn.Status);

        var studentAfterReturn = await verifyDb.Students
            .SingleAsync(s => s.Id == studentId);

        Assert.Equal("برادر قبلی", studentAfterReturn.BrotherName);
        Assert.Equal("کاکای قبلی", studentAfterReturn.PaternalUncleName);
        Assert.Equal("مامای قبلی", studentAfterReturn.MaternalUncleName);
        Assert.Equal("پسر کاکای قبلی", studentAfterReturn.PaternalCousinName);
        Assert.Equal("پسر مامای قبلی", studentAfterReturn.MaternalCousinName);

        Assert.Equal(1, await verifyDb.Students.CountAsync());
        Assert.Equal(1, await verifyDb.StudentSchoolRecords.CountAsync());
        Assert.Equal(2, await verifyDb.StudentEnrollments.CountAsync());

        var statusHistory = await verifyDb.StudentSchoolRecordStatusHistories
            .SingleAsync(h => h.StudentSchoolRecordId == originalRecordId);

        Assert.Equal(StudentSchoolRecordStatus.Absent, statusHistory.PreviousStatus);
        Assert.Equal(StudentSchoolRecordStatus.Active, statusHistory.NewStatus);
        Assert.Equal(
            "شاگرد پس از محرومیت از امتحان، در سال تعلیمی جدید دوباره ثبت‌نام شد.",
            statusHistory.Reason);

        // بررسی نمایش تاریخچه وضعیت از طریق API
        var recordResponse = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        Assert.Equal(HttpStatusCode.OK, recordResponse.StatusCode);

        var recordJson = await recordResponse.Content.ReadAsStringAsync();

        using var recordDocument = JsonDocument.Parse(recordJson);

        var schoolRecordFromApi = recordDocument.RootElement
            .GetProperty("schoolRecords")
            .EnumerateArray()
            .Single();

        var statusHistoryFromApi = schoolRecordFromApi
            .GetProperty("statusHistory");

        Assert.Single(statusHistoryFromApi.EnumerateArray());

        var historyItem = statusHistoryFromApi[0];

        Assert.Equal(
            statusHistory.Id,
            historyItem.GetProperty("historyId").GetGuid());

        Assert.Equal(
            statusHistory.Reason,
            historyItem.GetProperty("reason").GetString());
    }


    [Fact]
    public async Task GetAllStudents_ShouldReturnActiveStudentsOfSchool()
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        var result = document.RootElement;

        Assert.Equal(1, result.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, result.GetProperty("page").GetInt32());
        Assert.Equal(20, result.GetProperty("pageSize").GetInt32());

        var students = result.GetProperty("items");

        Assert.Equal(JsonValueKind.Array, students.ValueKind);
        Assert.Single(students.EnumerateArray());

        var returnedStudent = students[0];

        Assert.Equal(
            studentId,
            returnedStudent.GetProperty("id").GetGuid());

        Assert.Equal(
            "احمد",
            returnedStudent.GetProperty("name").GetString());

        Assert.Equal(
            "STD-0001",
            returnedStudent.GetProperty("studentNumber").GetString());
    }

    [Fact]
    public async Task GetAllStudents_ShouldFilterByAcademicYearId()
    {
        await CreateStudentAsync();

        Guid activeYearId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            activeYearId = await db.AcademicYears
                .Where(y =>
                    y.SchoolId == _schoolId
                    && y.Status == AcademicYearStatus.Active)
                .Select(y => y.Id)
                .SingleAsync();
        }

        // سال فعال همان مکتب باید پذیرفته شود.
        var activeYearResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?academicYearId={activeYearId}");

        Assert.Equal(HttpStatusCode.OK, activeYearResponse.StatusCode);

        using (var document = JsonDocument.Parse(
            await activeYearResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(
                1,
                document.RootElement.GetProperty("totalCount").GetInt32());
        }

        Guid foreignYearId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            // سال قبلی را غیرفعال و سال بعدی را فعال می‌کنیم.
            await CreateNextAcademicYearSectionAsync(db, _schoolId);

            var foreignSchool = new School("مکتب دیگر برای آزمایش سال تعلیمی");
            db.Schools.Add(foreignSchool);
            await db.SaveChangesAsync();

            var foreignYear = new AcademicYear(
                foreignSchool.Id,
                "۱۴۰۵",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            foreignYear.Activate();

            db.AcademicYears.Add(foreignYear);
            await db.SaveChangesAsync();

            foreignYearId = foreignYear.Id;
        }

        // سال Superseded همان مکتب نباید پذیرفته شود.
        var inactiveYearResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?academicYearId={activeYearId}");

        Assert.Equal(HttpStatusCode.BadRequest, inactiveYearResponse.StatusCode);

        // سال متعلق به مکتب دیگر نباید به‌عنوان سال این مکتب پذیرفته شود.
        var foreignYearResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?academicYearId={foreignYearId}");

        Assert.Equal(HttpStatusCode.NotFound, foreignYearResponse.StatusCode);
    }

    [Fact]
    public async Task GetAllStudents_ShouldReturnCorrectRecordStatus()
    {
        await CreateStudentAsync();

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var result = document.RootElement;

        Assert.Equal(1, result.GetProperty("totalCount").GetInt32());

        var students = result.GetProperty("items");
        Assert.Single(students.EnumerateArray());

        var returnedStudent = students[0];

        Assert.Equal(
            (int)StudentSchoolRecordStatus.Active,
            returnedStudent.GetProperty("recordStatus").GetInt32());
    }

    [Fact]
    public async Task GetAllStudents_ShouldSearchByNameAndFoundationNumber()
    {
        await CreateStudentWithDetailsAsync("سارا احمدی", "اساس-الف");
        await CreateStudentWithDetailsAsync("مریم محمدی", "اساس-ب");
        await CreateStudentWithDetailsAsync("لیلا محمودی", "اساس-ج");

        var nameResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?search=سارا");

        Assert.Equal(HttpStatusCode.OK, nameResponse.StatusCode);

        using var nameDocument = JsonDocument.Parse(
            await nameResponse.Content.ReadAsStringAsync());

        var nameResult = nameDocument.RootElement;
        Assert.Equal(1, nameResult.GetProperty("totalCount").GetInt32());
        Assert.Equal("سارا احمدی", nameResult.GetProperty("items")[0]
            .GetProperty("name").GetString());

        var foundationResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?search=اساس-ب");

        Assert.Equal(HttpStatusCode.OK, foundationResponse.StatusCode);

        using var foundationDocument = JsonDocument.Parse(
            await foundationResponse.Content.ReadAsStringAsync());

        var foundationResult = foundationDocument.RootElement;
        Assert.Equal(1, foundationResult.GetProperty("totalCount").GetInt32());
        Assert.Equal("مریم محمدی", foundationResult.GetProperty("items")[0]
            .GetProperty("name").GetString());
    }

    [Fact]
    public async Task GetAllStudents_ShouldReturnRequestedPageAndTotalCount()
    {
        await CreateStudentWithDetailsAsync("احمد اول", "اساس-۱");
        await CreateStudentWithDetailsAsync("احمد دوم", "اساس-۲");
        await CreateStudentWithDetailsAsync("احمد سوم", "اساس-۳");

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students?page=2&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var result = document.RootElement;
        Assert.Equal(3, result.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, result.GetProperty("page").GetInt32());
        Assert.Equal(2, result.GetProperty("pageSize").GetInt32());

        var items = result.GetProperty("items");
        Assert.Single(items.EnumerateArray());
        Assert.Equal("احمد سوم", items[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=101")]
    public async Task GetAllStudents_WithInvalidPagination_ShouldReturnBadRequest(
        string queryString)
    {
        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetStudentById_ShouldReturnStudentDetails()
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students/{studentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        var student = document.RootElement;

        Assert.Equal(
            studentId,
            student.GetProperty("id").GetGuid());

        Assert.Equal(
            _schoolId,
            student.GetProperty("schoolId").GetGuid());

        Assert.Equal(
            "احمد",
            student.GetProperty("name").GetString());

        Assert.Equal(
            "محمود",
            student.GetProperty("fatherName").GetString());

        Assert.Equal(
            "STD-0001",
            student.GetProperty("studentNumber").GetString());
    }

    [Fact]
    public async Task GetStudentRecord_ShouldReturnSchoolRecordsAndEnrollmentHistory()
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        var record = document.RootElement;

        Assert.Equal(
            studentId,
            record.GetProperty("studentId").GetGuid());

        var schoolRecords = record.GetProperty("schoolRecords");

        Assert.Single(schoolRecords.EnumerateArray());

        var schoolRecord = schoolRecords[0];

        Assert.Equal(
            _schoolId,
            schoolRecord.GetProperty("schoolId").GetGuid());

        Assert.Equal(
            "STD-0001",
            schoolRecord.GetProperty("studentNumber").GetString());

        var enrollments = schoolRecord.GetProperty("enrollments");

        Assert.Single(enrollments.EnumerateArray());

        var enrollment = enrollments[0];

        Assert.Equal(
            _classSectionId,
            enrollment.GetProperty("classSectionId").GetGuid());

        Assert.Equal(
            "الف",
            enrollment.GetProperty("sectionName").GetString());
    }


    [Fact]
    public async Task GetStudentRecord_ShouldIncludeRecordsFromMultipleSchools()
    {
        var studentId = await CreateStudentAsync();

        Guid secondSchoolId;
        Guid secondSectionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var secondSchool = new School("مکتب دوم آزمایشی");
            db.Schools.Add(secondSchool);
            await db.SaveChangesAsync();

            secondSchoolId = secondSchool.Id;

            await AddSchoolPrincipalMembershipAsync(secondSchoolId);

            var year = new AcademicYear(
                secondSchoolId,
                "۱۴۰۵",
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20));

            year.Activate();

            var grade = await db.Grades.FirstAsync();

            var section = new ClassSection(year.Id, grade.Id, "الف");

            db.AcademicYears.Add(year);
            db.ClassSections.Add(section);

            await db.SaveChangesAsync();

            secondSectionId = section.Id;
        }

        var enrollmentResponse = await _client.PostAsJsonAsync(
            $"/api/schools/{secondSchoolId}/students",
            new
            {
                studentId,
                classSectionId = secondSectionId,
                foundationNumber = "۲۰۰۱"
            });

        Assert.Equal(HttpStatusCode.Created, enrollmentResponse.StatusCode);

        var response = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        var schoolRecords = document.RootElement
            .GetProperty("schoolRecords");

        Assert.Equal(2, schoolRecords.GetArrayLength());

        foreach (var schoolRecord in schoolRecords.EnumerateArray())
        {
            Assert.Single(
                schoolRecord.GetProperty("enrollments").EnumerateArray());
        }

        Assert.Contains(
            schoolRecords.EnumerateArray(),
            record => record.GetProperty("schoolId").GetGuid() == _schoolId);

        Assert.Contains(
            schoolRecords.EnumerateArray(),
            record => record.GetProperty("schoolId").GetGuid() == secondSchoolId);
    }

    [Fact]
    public async Task GetStudentById_ShouldNotExposeStudentWithoutSchoolRecord()
    {
        var studentId = await CreateStudentAsync();

        Guid secondSchoolId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var secondSchool = new School("مکتب دوم آزمایشی");
            db.Schools.Add(secondSchool);

            await db.SaveChangesAsync();

            secondSchoolId = secondSchool.Id;

            await AddSchoolPrincipalMembershipAsync(secondSchoolId);
        }

        var response = await _client.GetAsync(
            $"/api/schools/{secondSchoolId}/students/{studentId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }


    [Fact]
    public async Task UpdateStudent_ShouldUpdateStudentAndSchoolRecord()
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            new
            {
                name = "احمد جدید",
                fatherName = "محمود جدید",
                grandfatherName = "عبدالله",
                motherName = "فاطمه",
                birthDate = "2012-05-10",
                birthYear = "۱۳۹۱",
                birthPlace = "هرات",
                province = "هرات",
                district = "انجیل",
                village = "قریه نمونه",
                gender = "Male",
                nationality = "افغان",
                religion = "اسلام",
                fatherOccupation = "معلم",
                fatherEducationLevel = "لیسانس",
                motherTongue = "دری",
                fatherTongue = "دری",
                studentTazkiraNumber = "۱۲۳۴۵",
                fatherTazkiraNumber = "۶۷۸۹۰",
                guardianName = "محمود",
                guardianPhone = "۰۷۰۰۰۰۰۰۰۰",
                currentAddress = "هرات، ناحیه اول",
                permanentAddress = "هرات، انجیل",
                healthStatus = "سالم",
                photoPath = "students/ahmad.jpg",
                foundationNumber = "۲۰۰۲"
            });

        Assert.Equal(
            System.Net.HttpStatusCode.NoContent,
            response.StatusCode);

        var recordResponse = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        recordResponse.EnsureSuccessStatusCode();

        var json = await recordResponse.Content.ReadAsStringAsync();
        using var document = System.Text.Json.JsonDocument.Parse(json);

        var root = document.RootElement;

        Assert.Equal("احمد جدید", root.GetProperty("name").GetString());
        Assert.Equal("محمود جدید", root.GetProperty("fatherName").GetString());

        var schoolRecord = root
            .GetProperty("schoolRecords")
            .EnumerateArray()
            .Single();

        Assert.Equal(
            "STD-0001",
            schoolRecord.GetProperty("studentNumber").GetString());

        Assert.Equal(
            "۲۰۰۲",
            schoolRecord.GetProperty("foundationNumber").GetString());

        Assert.Single(
            schoolRecord.GetProperty("enrollments").EnumerateArray());
    }


    [Fact]
    public async Task CreateStudent_WithCloseRelatives_ShouldTrimAndPersistAllFields()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                name = "احمد",
                fatherName = "محمود",
                classSectionId = _classSectionId,
                brotherName = "  علی  ",
                paternalUncleName = "  کریم  ",
                maternalUncleName = "  رحیم  ",
                paternalCousinName = "  حامد  ",
                maternalCousinName = "  فرید  "
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var studentId = await ReadStudentIdAsync(response);

        var getResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students/{studentId}");

        getResponse.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await getResponse.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal("علی", root.GetProperty("brotherName").GetString());
        Assert.Equal("کریم", root.GetProperty("paternalUncleName").GetString());
        Assert.Equal("رحیم", root.GetProperty("maternalUncleName").GetString());
        Assert.Equal("حامد", root.GetProperty("paternalCousinName").GetString());
        Assert.Equal("فرید", root.GetProperty("maternalCousinName").GetString());
    }

    [Fact]
    public async Task CreateStudent_WithTooLongCloseRelative_ShouldNotPersistStudent()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                name = "احمد",
                fatherName = "محمود",
                classSectionId = _classSectionId,
                brotherName = new string('ا', 151)
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        Assert.Equal(0, await db.Students.CountAsync());
        Assert.Equal(0, await db.StudentSchoolRecords.CountAsync());
        Assert.Equal(0, await db.StudentEnrollments.CountAsync());
    }

    [Fact]
    public async Task UpdateStudent_ShouldUpdateAndClearCloseRelatives()
    {
        var studentId = await CreateStudentAsync();

        var updateResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(
                brotherName: "علی",
                paternalUncleName: "کریم",
                maternalUncleName: "رحیم",
                paternalCousinName: "حامد",
                maternalCousinName: "فرید"));

        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var clearResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(
                brotherName: "  ",
                paternalUncleName: null,
                maternalUncleName: "",
                paternalCousinName: " ",
                maternalCousinName: null));

        Assert.Equal(HttpStatusCode.NoContent, clearResponse.StatusCode);

        var getResponse = await _client.GetAsync(
            $"/api/schools/{_schoolId}/students/{studentId}");

        getResponse.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await getResponse.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("brotherName").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("paternalUncleName").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("maternalUncleName").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("paternalCousinName").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("maternalCousinName").ValueKind);
    }

    [Fact]
    public async Task UpdateStudent_WithTooLongCloseRelative_ShouldNotPersistPartialChanges()
    {
        var studentId = await CreateStudentAsync();

        var initialResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(
                brotherName: "برادر قبلی",
                paternalUncleName: "کاکای قبلی",
                maternalUncleName: "مامای قبلی",
                paternalCousinName: "پسر کاکای قبلی",
                maternalCousinName: "پسر مامای قبلی"));

        Assert.Equal(HttpStatusCode.NoContent, initialResponse.StatusCode);

        var invalidResponse = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(
                name: "نام نباید ذخیره شود",
                brotherName: "برادر جدید",
                paternalUncleName: "کاکای جدید",
                maternalUncleName: "مامای جدید",
                paternalCousinName: "پسر کاکای جدید",
                maternalCousinName: new string('ا', 151)));

        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var student = await db.Students.SingleAsync(s => s.Id == studentId);

        Assert.Equal("احمد جدید", student.Name);
        Assert.Equal("برادر قبلی", student.BrotherName);
        Assert.Equal("کاکای قبلی", student.PaternalUncleName);
        Assert.Equal("مامای قبلی", student.MaternalUncleName);
        Assert.Equal("پسر کاکای قبلی", student.PaternalCousinName);
        Assert.Equal("پسر مامای قبلی", student.MaternalCousinName);
    }

    [Fact]
    public async Task UpdateStudent_WithoutSchoolRecord_ShouldReturnNotFound()
    {
        var studentId = await CreateStudentAsync();

        Guid secondSchoolId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
            var secondSchool = new School("مکتب بدون پرونده شاگرد");

            db.Schools.Add(secondSchool);
            await db.SaveChangesAsync();

            secondSchoolId = secondSchool.Id;

            await AddSchoolPrincipalMembershipAsync(secondSchoolId);
        }

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{secondSchoolId}/students/{studentId}",
            CreateUpdateRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("", "محمود")]
    [InlineData("احمد", "")]
    public async Task UpdateStudent_WithEmptyRequiredName_ShouldReturnBadRequest(
        string name,
        string fatherName)
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(name, fatherName));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var student = await db.Students.SingleAsync(s => s.Id == studentId);

        Assert.Equal("احمد", student.Name);
        Assert.Equal("محمود", student.FatherName);
    }

    [Fact]
    public async Task UpdateStudent_WithTooLongFoundationNumber_ShouldReturnBadRequest()
    {
        var studentId = await CreateStudentAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}",
            CreateUpdateRequest(foundationNumber: new string('۱', 101)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var record = await db.StudentSchoolRecords
            .SingleAsync(r => r.StudentId == studentId && r.SchoolId == _schoolId);

        Assert.Equal("۱۰۰۱", record.FoundationNumber);
    }


    [Fact]
    public async Task ChangeStudentClassSection_ShouldUpdateEnrollmentAndCreateHistory()
    {
        var studentId = await CreateStudentAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var enrollment = await db.StudentEnrollments
            .SingleAsync();

        var enrollmentId = enrollment.Id;
        var originalEnrolledAtUtc = enrollment.EnrolledAtUtc;
        var originalStatus = enrollment.Status;
        var previousSectionId = enrollment.ClassSectionId;

        var academicYear = await db.AcademicYears
            .SingleAsync(y => y.Id == enrollment.AcademicYearId);

        var grade = await db.Grades.FirstAsync();

        var newSection = new ClassSection(
            academicYear.Id,
            grade.Id,
            "ب");

        db.ClassSections.Add(newSection);
        await db.SaveChangesAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}/class-section",
            new
            {
                classSectionId = newSection.Id,
                reason = "اصلاح سطح تعلیمی شاگرد"
            });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider
            .GetRequiredService<SchoolDbContext>();

        var updatedEnrollment = await verifyDb.StudentEnrollments
            .SingleAsync(e => e.Id == enrollmentId);

        Assert.Equal(newSection.Id, updatedEnrollment.ClassSectionId);
        Assert.Equal(enrollmentId, updatedEnrollment.Id);
        Assert.Equal(originalEnrolledAtUtc, updatedEnrollment.EnrolledAtUtc);
        Assert.Equal(originalStatus, updatedEnrollment.Status);
        Assert.Null(updatedEnrollment.EndedAtUtc);

        var history = await verifyDb.StudentEnrollmentClassChanges
            .SingleAsync();

        Assert.Equal(enrollmentId, history.StudentEnrollmentId);
        Assert.Equal(updatedEnrollment.AcademicYearId, history.AcademicYearId);
        Assert.Equal(previousSectionId, history.PreviousClassSectionId);
        Assert.Equal(newSection.Id, history.NewClassSectionId);
        Assert.Equal("اصلاح سطح تعلیمی شاگرد", history.Reason);
        Assert.True(history.ChangedAtUtc > DateTime.MinValue);

        // بررسی نمایش تاریخچه تغییر صنف در پاسخ API سوابق شاگرد
        var previousSection = await verifyDb.ClassSections
            .SingleAsync(section => section.Id == previousSectionId);

        var recordResponse = await _client.GetAsync(
            $"/api/students/{studentId}/record");

        Assert.Equal(HttpStatusCode.OK, recordResponse.StatusCode);

        var json = await recordResponse.Content.ReadAsStringAsync();

        using var document = System.Text.Json.JsonDocument.Parse(json);

        var schoolRecord = document.RootElement
            .GetProperty("schoolRecords")
            .EnumerateArray()
            .Single(item =>
                item.GetProperty("schoolId").GetGuid() == _schoolId);

        var enrollmentHistory = schoolRecord
            .GetProperty("enrollments")
            .EnumerateArray()
            .Single(item =>
                item.GetProperty("enrollmentId").GetGuid() == enrollmentId);

        var classChange = enrollmentHistory
            .GetProperty("classChanges")
            .EnumerateArray()
            .Single();

        Assert.Equal(
            history.Id,
            classChange.GetProperty("changeId").GetGuid());

        Assert.Equal(
            previousSectionId,
            classChange.GetProperty("previousClassSectionId").GetGuid());

        Assert.Equal(
            previousSection.Name,
            classChange.GetProperty("previousSectionName").GetString());

        Assert.Equal(
            newSection.Id,
            classChange.GetProperty("newClassSectionId").GetGuid());

        Assert.Equal(
            newSection.Name,
            classChange.GetProperty("newSectionName").GetString());

        Assert.Equal(
            "اصلاح سطح تعلیمی شاگرد",
            classChange.GetProperty("reason").GetString());

        Assert.Equal(
            history.ChangedAtUtc,
            classChange.GetProperty("changedAtUtc").GetDateTime());
    }

    [Fact]
    public async Task ChangeStudentClassSection_WithEmptyReason_ShouldReturnBadRequest()
    {
        var studentId = await CreateStudentAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var grade = await db.Grades.FirstAsync();
        var academicYear = await db.AcademicYears
            .SingleAsync(y => y.SchoolId == _schoolId);

        var newSection = new ClassSection(
            academicYear.Id,
            grade.Id,
            "ب");

        db.ClassSections.Add(newSection);
        await db.SaveChangesAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}/class-section",
            new
            {
                classSectionId = newSection.Id,
                reason = ""
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(
            _classSectionId,
            (await db.StudentEnrollments.SingleAsync()).ClassSectionId);

        Assert.Equal(
            0,
            await db.StudentEnrollmentClassChanges.CountAsync());
    }

    [Fact]
    public async Task ChangeStudentClassSection_WithInactiveSection_ShouldReturnBadRequest()
    {
        var studentId = await CreateStudentAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var grade = await db.Grades.FirstAsync();
        var academicYear = await db.AcademicYears
            .SingleAsync(y => y.SchoolId == _schoolId);

        var inactiveSection = new ClassSection(
            academicYear.Id,
            grade.Id,
            "ب");

        inactiveSection.Deactivate();

        db.ClassSections.Add(inactiveSection);
        await db.SaveChangesAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}/class-section",
            new
            {
                classSectionId = inactiveSection.Id,
                reason = "تغییر صنف"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(
            _classSectionId,
            (await db.StudentEnrollments.SingleAsync()).ClassSectionId);

        Assert.Equal(
            0,
            await db.StudentEnrollmentClassChanges.CountAsync());
    }

    [Fact]
    public async Task ChangeStudentClassSection_WithInactiveEnrollment_ShouldReturnConflict()
    {
        var studentId = await CreateStudentAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var enrollment = await db.StudentEnrollments.SingleAsync();
        enrollment.Withdraw();

        var grade = await db.Grades.FirstAsync();
        var academicYear = await db.AcademicYears
            .SingleAsync(y => y.SchoolId == _schoolId);

        var newSection = new ClassSection(
            academicYear.Id,
            grade.Id,
            "ب");

        db.ClassSections.Add(newSection);
        await db.SaveChangesAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/schools/{_schoolId}/students/{studentId}/class-section",
            new
            {
                classSectionId = newSection.Id,
                reason = "تغییر صنف"
            });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        Assert.Equal(
            _classSectionId,
            enrollment.ClassSectionId);

        Assert.Equal(
            0,
            await db.StudentEnrollmentClassChanges.CountAsync());
    }

    [Fact]
    public async Task StudentAnnualDeprivationRecord_ShouldAllowOnlyOneRecordPerEnrollment()
    {
        await CreateStudentAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

            var enrollment = await db.StudentEnrollments.SingleAsync();

            var firstRecord = new StudentAnnualDeprivationRecord(
                enrollment.Id,
                false,
                10,
                5,
                "RULE-1",
                "اولین ارزیابی محرومیت");

            db.StudentAnnualDeprivationRecords.Add(firstRecord);

            await db.SaveChangesAsync();

            var duplicateRecord = new StudentAnnualDeprivationRecord(
                enrollment.Id,
                true,
                20,
                15,
                "RULE-1",
                "ارزیابی تکراری");

            db.StudentAnnualDeprivationRecords.Add(duplicateRecord);

            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var verifyDb = verifyScope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            Assert.Equal(
                1,
                await verifyDb.StudentAnnualDeprivationRecords.CountAsync());
        }
    }

    private static object CreateUpdateRequest(
        string name = "احمد جدید",
        string fatherName = "محمود جدید",
        string? foundationNumber = "۲۰۰۲",
        string? brotherName = null,
        string? paternalUncleName = null,
        string? maternalUncleName = null,
        string? paternalCousinName = null,
        string? maternalCousinName = null)
    {
        return new
        {
            name,
            fatherName,
            grandfatherName = "عبدالله",
            motherName = "فاطمه",
            birthDate = "2012-05-10",
            birthYear = "۱۳۹۱",
            birthPlace = "هرات",
            province = "هرات",
            district = "انجیل",
            village = "قریه نمونه",
            gender = "Male",
            nationality = "افغان",
            religion = "اسلام",
            fatherOccupation = "معلم",
            fatherEducationLevel = "لیسانس",
            motherTongue = "دری",
            fatherTongue = "دری",
            studentTazkiraNumber = "۱۲۳۴۵",
            fatherTazkiraNumber = "۶۷۸۹۰",
            guardianName = "محمود",
            guardianPhone = "۰۷۰۰۰۰۰۰۰۰",
            currentAddress = "هرات",
            permanentAddress = "انجیل",
            healthStatus = "سالم",
            photoPath = "students/ahmad.jpg",
            foundationNumber,
            brotherName,
            paternalUncleName,
            maternalUncleName,
            paternalCousinName,
            maternalCousinName
        };
    }

    private async Task<Guid> CreateStudentWithDetailsAsync(
        string name,
        string foundationNumber)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                name,
                fatherName = "پدر آزمایشی",
                classSectionId = _classSectionId,
                foundationNumber
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadStudentIdAsync(response);
    }

    private async Task<Guid> CreateStudentAsync()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/schools/{_schoolId}/students",
            new
            {
                name = "احمد",
                fatherName = "محمود",
                classSectionId = _classSectionId,
                foundationNumber = "۱۰۰۱"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadStudentIdAsync(response);
    }

    private async Task AddSchoolPrincipalMembershipAsync(Guid schoolId)
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();

        var testUserId = Guid.Parse(
            "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        var role = await db.Roles.SingleAsync(
            r => r.Name == RoleNames.SchoolPrincipal);

        var membership = new SchoolUserMembership
        {
            Id = Guid.NewGuid(),
            UserId = testUserId,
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

        await db.SaveChangesAsync();
    }

    private static async Task<Guid> ReadStudentIdAsync(
        HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        return document.RootElement
            .GetProperty("id")
            .GetGuid();
    }

    private static async Task<Guid> CreateNextAcademicYearSectionAsync(
        SchoolDbContext db,
        Guid schoolId)
    {
        var currentYear = await db.AcademicYears
            .SingleAsync(y =>
                y.SchoolId == schoolId
                && y.Status == AcademicYearStatus.Active);

        currentYear.Supersede();

        var nextYear = new AcademicYear(
            schoolId,
            "۱۴۰۶",
            new DateOnly(2027, 3, 21),
            new DateOnly(2028, 3, 20));

        nextYear.Activate();

        var grade = await db.Grades.FirstAsync();

        var section = new ClassSection(
            nextYear.Id,
            grade.Id,
            "الف");

        db.AcademicYears.Add(nextYear);
        db.ClassSections.Add(section);

        await db.SaveChangesAsync();

        return section.Id;
    }

    private sealed class CustomWebApplicationFactory
        : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection;

        public CustomWebApplicationFactory()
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
                        descriptor.ServiceType == typeof(IHostedService)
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
}
