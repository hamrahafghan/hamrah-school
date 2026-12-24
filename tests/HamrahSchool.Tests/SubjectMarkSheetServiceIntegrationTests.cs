using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class SubjectMarkSheetServiceIntegrationTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private SchoolDbContext _db = null!;
    private SubjectMarkSheetService _service = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new SchoolDbContext(options);

        await _db.Database.EnsureCreatedAsync();

        _service = new SubjectMarkSheetService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task CreateAsync_ShouldCreateEntriesOnlyForEligibleStudents()
    {
        // Arrange: مکتب
        var school = new School("مکتب آزمایشی");
        _db.Schools.Add(school);
        await _db.SaveChangesAsync();

        // Arrange: سال تعلیمی فعال
        var academicYear = new AcademicYear(
            school.Id,
            "۱۴۰۵",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));

        academicYear.Activate();

        _db.AcademicYears.Add(academicYear);
        await _db.SaveChangesAsync();

        // Arrange: صنف و شعبه
        var grade = new Grade(1, "صنف اول");
        _db.Grades.Add(grade);
        await _db.SaveChangesAsync();

        var section = new ClassSection(
            academicYear.Id,
            grade.Id,
            "الف");

        _db.ClassSections.Add(section);

        // Arrange: نصاب و مضمون
        var curriculumPlan = new CurriculumPlan(
            "نصاب آزمایشی",
            "۱۴۰۵");
        curriculumPlan.ApproveAndActivate();

        var subject = new Subject(
            "TEST-001",
            "مضمون آزمایشی");

        _db.CurriculumPlans.Add(curriculumPlan);
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        var gradeSubject = new GradeSubject(
            curriculumPlan.Id,
            subject.Id,
            grade.GradeNumber,
            4);

        _db.GradeSubjects.Add(gradeSubject);

        // Arrange: استاد
        var teacher = new Teacher(
            school.Id,
            "TCH-TEST-001",
            "استاد",
            "آزمایشی",
            "نام پدر",
            TeacherGender.Male);

        _db.Teachers.Add(teacher);
        await _db.SaveChangesAsync();

        // شاگرد اول: پرونده و ثبت‌نام فعال
        var eligibleEnrollment = await CreateEnrollmentAsync(
            school.Id,
            academicYear.Id,
            section.Id,
            "شاگرد واجد شرایط",
            "شماره ۱",
            StudentSchoolRecordStatus.Active,
            false);

        // شاگرد دوم: ثبت‌نام فعال، اما پرونده غایب
        await CreateEnrollmentAsync(
            school.Id,
            academicYear.Id,
            section.Id,
            "شاگرد غایب",
            "شماره ۲",
            StudentSchoolRecordStatus.Absent,
            false);

        // شاگرد سوم: پرونده فعال، اما ثبت‌نام انتقال‌یافته
        await CreateEnrollmentAsync(
            school.Id,
            academicYear.Id,
            section.Id,
            "شاگرد انتقال‌یافته",
            "شماره ۳",
            StudentSchoolRecordStatus.Active,
            true);

        await _db.SaveChangesAsync();

        // Act: ایجاد شقه چهارونیم‌ماهه
        var markSheet = await _service.CreateAsync(
            academicYear.Id,
            section.Id,
            gradeSubject.Id,
            teacher.Id,
            MarkSheetPeriod.MidYear,
            20,
            10,
            5,
            5);

        // Assert
        Assert.NotEqual(Guid.Empty, markSheet.Id);
        Assert.Equal(MarkSheetPeriod.MidYear, markSheet.Period);
        Assert.Equal(40, markSheet.GetTotalMaximum());

        var entries = await _db.SubjectMarkSheetEntries
            .Where(e => e.SubjectMarkSheetId == markSheet.Id)
            .ToListAsync();

        Assert.Single(entries);
        Assert.Equal(
            eligibleEnrollment.Id,
            entries[0].StudentEnrollmentId);

        Assert.Equal(0, entries[0].GetTotalMark());

        // ثبت نمرات معتبر باید موفق شود.
        var updatedEntry = await _service.UpdateEntryMarksAsync(
            markSheet.Id,
            entries[0].Id,
            18,
            9,
            4,
            5);

        Assert.Equal(36, updatedEntry.GetTotalMark());

        // بررسی ذخیره نمرات در دیتابیس پس از خواندن مجدد.
        _db.ChangeTracker.Clear();

        var persistedEntry = await _db.SubjectMarkSheetEntries
            .FirstAsync(e => e.Id == entries[0].Id);

        Assert.Equal(18, persistedEntry.WrittenMark);
        Assert.Equal(9, persistedEntry.OralMark);
        Assert.Equal(4, persistedEntry.ClassActivityMark);
        Assert.Equal(5, persistedEntry.HomeworkMark);
        Assert.Equal(36, persistedEntry.GetTotalMark());

        // خواندن شقه از طریق سرویس
        var retrievedSheet = await _service.GetByIdAsync(markSheet.Id);

        Assert.NotNull(retrievedSheet);
        Assert.Equal(markSheet.Id, retrievedSheet.Id);

        // خواندن ردیف‌های شقه از طریق سرویس
        var retrievedEntries = await _service.GetEntriesAsync(markSheet.Id);

        Assert.Single(retrievedEntries);
        Assert.Equal(entries[0].Id, retrievedEntries[0].Id);
        Assert.Equal(36, retrievedEntries[0].GetTotalMark());

        // شقه ناموجود نباید فهرست ردیف داشته باشد.
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.GetEntriesAsync(Guid.NewGuid()));

        // نمره بیشتر از سقف بخش تحریری نباید پذیرفته شود.
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.UpdateEntryMarksAsync(
                markSheet.Id,
                entries[0].Id,
                21,
                9,
                4,
                5));

        // ایجاد شقه تکراری برای همان مضمون، شعبه، سال و دوره مجاز نیست.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(
                academicYear.Id,
                section.Id,
                gradeSubject.Id,
                teacher.Id,
                MarkSheetPeriod.MidYear,
                20,
                10,
                5,
                5));

        // سال تعلیمی Upcoming نباید اجازه ایجاد شقه بدهد.
        var upcomingYear = new AcademicYear(
            school.Id,
            "۱۴۰۶",
            new DateOnly(2027, 3, 21),
            new DateOnly(2028, 3, 20));

        _db.AcademicYears.Add(upcomingYear);
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(
                upcomingYear.Id,
                section.Id,
                gradeSubject.Id,
                teacher.Id,
                MarkSheetPeriod.MidYear,
                20,
                10,
                5,
                5));
    }

    private async Task<StudentEnrollment> CreateEnrollmentAsync(
        Guid schoolId,
        Guid academicYearId,
        Guid sectionId,
        string studentName,
        string studentNumber,
        StudentSchoolRecordStatus recordStatus,
        bool transferEnrollment)
    {
        var student = new Student(
            studentName,
            "نام پدر");

        _db.Students.Add(student);
        await _db.SaveChangesAsync();

        var record = new StudentSchoolRecord(
            student.Id,
            schoolId,
            studentNumber,
            null,
            new DateOnly(2026, 3, 21));

        if (recordStatus != StudentSchoolRecordStatus.Active)
            record.ChangeStatus(recordStatus);

        _db.StudentSchoolRecords.Add(record);
        await _db.SaveChangesAsync();

        var enrollment = new StudentEnrollment(
            record.Id,
            academicYearId,
            sectionId);

        if (transferEnrollment)
            enrollment.Transfer();

        _db.StudentEnrollments.Add(enrollment);
        await _db.SaveChangesAsync();

        return enrollment;
    }
}
