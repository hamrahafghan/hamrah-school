using HamrahSchool.API.Services;
using HamrahSchool.API.Contracts.TeacherTeaching;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Tests;

public sealed class TeacherTeachingServiceIntegrationTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private SchoolDbContext _db = null!;
    private TeacherTeachingService _service = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection(
            $"Data Source=TeacherTeaching-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new SchoolDbContext(options);
        await _db.Database.EnsureCreatedAsync();

        _service = new TeacherTeachingService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task CreateAssignment_ShouldSucceed_WhenTeacherHasSpecialty()
    {
        var data = await SeedAsync(weeklyHours: 5);

        await _service.AddSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            new(
                data.Subject.Id));

        var result = await _service.CreateAssignmentAsync(
            data.School.Id,
            data.Teacher.Id,
            new(
                data.AcademicYear.Id,
                data.Section.Id,
                data.GradeSubject.Id));

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(data.Teacher.Id, result.TeacherId);
        Assert.Equal(data.Subject.Id, result.SubjectId);
        Assert.Equal(5, result.WeeklyHours);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateAssignment_ShouldFail_WhenTeacherHasNoSpecialty()
    {
        var data = await SeedAsync(weeklyHours: 5);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAssignmentAsync(
                data.School.Id,
                data.Teacher.Id,
                new(
                    data.AcademicYear.Id,
                    data.Section.Id,
                    data.GradeSubject.Id)));
    }

    [Fact]
    public async Task CreateAssignment_ShouldNotExceedTeacherWeeklyCapacity()
    {
        var data = await SeedAsync(weeklyHours: 25);
        data.Teacher.SetWeeklyTeachingHours(24);
        await _db.SaveChangesAsync();

        await _service.AddSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            new(data.Subject.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAssignmentAsync(
                data.School.Id,
                data.Teacher.Id,
                new(
                    data.AcademicYear.Id,
                    data.Section.Id,
                    data.GradeSubject.Id)));
    }

    [Fact]
    public async Task CreateAssignment_ShouldRejectDuplicateAssignment()
    {
        var data = await SeedAsync(weeklyHours: 5);

        await _service.AddSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            new(data.Subject.Id));

        var request = new HamrahSchool.API.Contracts.TeacherTeaching
            .CreateTeacherAssignmentRequest(
                data.AcademicYear.Id,
                data.Section.Id,
                data.GradeSubject.Id);

        await _service.CreateAssignmentAsync(
            data.School.Id,
            data.Teacher.Id,
            request);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAssignmentAsync(
                data.School.Id,
                data.Teacher.Id,
                request));
    }

    [Fact]
    public async Task DeactivateSpecialty_ShouldFail_WhenActiveAssignmentExists()
    {
        var data = await SeedAsync(weeklyHours: 5);

        var specialty = await _service.AddSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            new(data.Subject.Id));

        await _service.CreateAssignmentAsync(
            data.School.Id,
            data.Teacher.Id,
            new(
                data.AcademicYear.Id,
                data.Section.Id,
                data.GradeSubject.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.DeactivateSpecialtyAsync(
                data.School.Id,
                data.Teacher.Id,
                specialty.Id));
    }

    [Fact]
    public async Task DeactivateSpecialty_ShouldSucceed_WhenNoActiveAssignmentExists()
    {
        var data = await SeedAsync(weeklyHours: 5);

        var specialty = await _service.AddSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            new(data.Subject.Id));

        var result = await _service.DeactivateSpecialtyAsync(
            data.School.Id,
            data.Teacher.Id,
            specialty.Id);

        Assert.True(result);

        var saved = await _db.TeacherSubjectSpecialties
            .SingleAsync(x => x.Id == specialty.Id);

        Assert.False(saved.IsActive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldSucceed_WithApprovedCurriculumForSelectedYear(
        bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4);
        if (primary)
            data.Teacher.SetPrimaryClassroomQualification(true);

        var result = await AssignAsync(data, primary);

        Assert.NotEmpty(result);
        Assert.All(result, item => Assert.Equal(data.AcademicYear.Id, item.AcademicYearId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldRejectInactiveCurriculum(bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4);
        if (primary) data.Teacher.SetPrimaryClassroomQualification(true);
        data.Curriculum.Deactivate();
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(data, primary));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldRejectUnapprovedCurriculum(bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4);
        if (primary) data.Teacher.SetPrimaryClassroomQualification(true);
        data.Curriculum.MakeDraft();
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(data, primary));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldRejectCurriculumForDifferentAcademicYear(bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4,
            curriculumYear: "۱۴۰۴");
        if (primary) data.Teacher.SetPrimaryClassroomQualification(true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(data, primary));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldRejectInactiveGradeSubject(bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4);
        if (primary) data.Teacher.SetPrimaryClassroomQualification(true);
        data.GradeSubject.Deactivate();
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(data, primary));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignment_ShouldRejectSectionFromAnotherAcademicYear(bool primary)
    {
        var data = await SeedAsync(primary ? 24 : 5, primary ? 1 : 4);
        if (primary) data.Teacher.SetPrimaryClassroomQualification(true);
        var otherYear = new AcademicYear(
            data.School.Id, "۱۴۰۶",
            new DateOnly(2027, 3, 21), new DateOnly(2028, 3, 20));
        _db.AcademicYears.Add(otherYear);
        await _db.SaveChangesAsync();

        if (primary)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.CreatePrimaryClassroomAssignmentsAsync(
                    data.School.Id, data.Teacher.Id,
                    new(otherYear.Id, data.Section.Id, data.Curriculum.Id)));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.CreateAssignmentAsync(
                    data.School.Id, data.Teacher.Id,
                    new(otherYear.Id, data.Section.Id, data.GradeSubject.Id)));
        }
    }

    [Fact]
    public async Task IndividualAssignment_ShouldRejectGradeSubjectForAnotherGrade()
    {
        var data = await SeedAsync(5);
        var otherSubject = new GradeSubject(
            data.Curriculum.Id, data.Subject.Id, 5, 4);
        _db.GradeSubjects.Add(otherSubject);
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAssignmentAsync(
                data.School.Id, data.Teacher.Id,
                new(data.AcademicYear.Id, data.Section.Id, otherSubject.Id)));
    }

    [Fact]
    public async Task PrimaryAssignments_ShouldShareOneGroup_AndAllowMultipleSubjects()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        var otherSubject = new Subject($"TEST-{Guid.NewGuid():N}", "مضمون دوم");
        _db.Subjects.Add(otherSubject);
        await _db.SaveChangesAsync();
        var secondGradeSubject = new GradeSubject(
            data.Curriculum.Id, otherSubject.Id, 1, 4);
        _db.GradeSubjects.Add(secondGradeSubject);
        data.GradeSubject.ChangeWeeklyHours(20);
        await _db.SaveChangesAsync();

        var assignments = await AssignAsync(data, primary: true);

        Assert.Equal(2, assignments.Count);
        var group = await _db.PrimaryClassroomAssignmentGroups
            .SingleAsync(x => x.AcademicYearId == data.AcademicYear.Id &&
                              x.ClassSectionId == data.Section.Id && x.IsActive);
        var rows = await _db.TeacherAssignments
            .Where(x => x.ClassSectionId == data.Section.Id && x.IsActive)
            .ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(group.Id, row.PrimaryClassroomAssignmentGroupId);
            Assert.Equal(data.Teacher.Id, row.TeacherId);
        });
    }

    [Fact]
    public async Task PrimaryAssignments_ShouldRejectSecondTeacherForActiveSection()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        await AssignAsync(data, primary: true);

        var secondTeacher = new Teacher(
            data.School.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد دوم", "آزمایشی", "محمد", TeacherGender.Male);
        secondTeacher.SetPrimaryClassroomQualification(true);
        _db.Teachers.Add(secondTeacher);
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreatePrimaryClassroomAssignmentsAsync(
                data.School.Id, secondTeacher.Id,
                new(data.AcademicYear.Id, data.Section.Id, data.Curriculum.Id)));
    }

    [Fact]
    public async Task PrimaryAssignments_ConcurrentDifferentTeachers_OnlyOneSucceeds()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        var secondTeacher = new Teacher(
            data.School.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد دوم", "آزمایشی", "محمد", TeacherGender.Male);
        secondTeacher.SetPrimaryClassroomQualification(true);
        _db.Teachers.Add(secondTeacher);
        await _db.SaveChangesAsync();

        using var startTogether = new Barrier(2);
        async Task<bool> TryAssignAsync(Guid teacherId)
        {
            return await Task.Run(async () =>
            {
                await using var connection = new SqliteConnection(_connection.ConnectionString);
                await connection.OpenAsync();
                var options = new DbContextOptionsBuilder<SchoolDbContext>()
                    .UseSqlite(connection)
                    .Options;
                await using var context = new SchoolDbContext(options);
                var service = new TeacherTeachingService(context);
                Assert.True(startTogether.SignalAndWait(TimeSpan.FromSeconds(15)));
                try
                {
                    await service.CreatePrimaryClassroomAssignmentsAsync(
                        data.School.Id, teacherId,
                        new(data.AcademicYear.Id, data.Section.Id, data.Curriculum.Id));
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            });
        }

        var results = await Task.WhenAll(
            TryAssignAsync(data.Teacher.Id), TryAssignAsync(secondTeacher.Id));

        Assert.Single(results, x => x);
        Assert.Single(await _db.PrimaryClassroomAssignmentGroups.ToListAsync(),
            x => x.AcademicYearId == data.AcademicYear.Id &&
                 x.ClassSectionId == data.Section.Id && x.IsActive);
    }

    [Fact]
    public async Task PrimaryGroup_CreationRacingDeactivation_LeavesValidState()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        await AssignAsync(data, primary: true);

        var secondTeacher = new Teacher(
            data.School.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد دوم", "آزمایشی", "محمد", TeacherGender.Male);
        secondTeacher.SetPrimaryClassroomQualification(true);
        _db.Teachers.Add(secondTeacher);
        await _db.SaveChangesAsync();

        using var startTogether = new Barrier(2);
        async Task<bool> RunAtGateAsync(
            Func<TeacherTeachingService, Task<bool>> operation)
        {
            return await Task.Run(async () =>
            {
                await using var connection = new SqliteConnection(_connection.ConnectionString);
                await connection.OpenAsync();
                var options = new DbContextOptionsBuilder<SchoolDbContext>()
                    .UseSqlite(connection)
                    .Options;
                await using var context = new SchoolDbContext(options);
                var service = new TeacherTeachingService(context);
                Assert.True(startTogether.SignalAndWait(TimeSpan.FromSeconds(15)));
                try
                {
                    return await operation(service);
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            });
        }

        var results = await Task.WhenAll(
            RunAtGateAsync(async service =>
            {
                await service.CreatePrimaryClassroomAssignmentsAsync(
                    data.School.Id, secondTeacher.Id,
                    new(data.AcademicYear.Id, data.Section.Id, data.Curriculum.Id));
                return true;
            }),
            RunAtGateAsync(service => service.DeactivatePrimaryClassroomAssignmentsAsync(
                data.School.Id, data.AcademicYear.Id, data.Section.Id)));

        Assert.Equal(2, results.Length);
        var activeGroups = await _db.PrimaryClassroomAssignmentGroups
            .Where(x => x.AcademicYearId == data.AcademicYear.Id &&
                        x.ClassSectionId == data.Section.Id && x.IsActive)
            .ToListAsync();
        Assert.InRange(activeGroups.Count, 0, 1);

        foreach (var group in activeGroups)
        {
            var activeRows = await _db.TeacherAssignments
                .Where(x => x.PrimaryClassroomAssignmentGroupId == group.Id && x.IsActive)
                .ToListAsync();
            Assert.NotEmpty(activeRows);
            Assert.All(activeRows, row =>
            {
                Assert.Equal(group.AcademicYearId, row.AcademicYearId);
                Assert.Equal(group.ClassSectionId, row.ClassSectionId);
                Assert.Equal(group.TeacherId, row.TeacherId);
            });
        }
    }

    [Fact]
    public async Task DeactivatePrimaryGroup_ShouldKeepHistory_AndAllowReplacement()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        var first = await AssignAsync(data, primary: true);
        var firstGroupId = (await _db.PrimaryClassroomAssignmentGroups
            .SingleAsync(x => x.IsActive)).Id;

        Assert.True(await _service.DeactivatePrimaryClassroomAssignmentsAsync(
            data.School.Id, data.AcademicYear.Id, data.Section.Id));
        Assert.All(await _db.TeacherAssignments.ToListAsync(), x => Assert.False(x.IsActive));
        Assert.False((await _db.PrimaryClassroomAssignmentGroups
            .SingleAsync(x => x.Id == firstGroupId)).IsActive);

        var replacement = await AssignAsync(data, primary: true);

        Assert.Equal(first.Count, replacement.Count);
        Assert.Equal(2, await _db.PrimaryClassroomAssignmentGroups.CountAsync());
        Assert.Equal(2, await _db.TeacherAssignments.CountAsync());
    }

    [Fact]
    public async Task CreatePrimaryGroup_ShouldRollbackAllRows_WhenAssignmentInsertFails()
    {
        var data = await SeedAsync(weeklyHours: 24, gradeNumber: 1);
        data.Teacher.SetPrimaryClassroomQualification(true);
        await _db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER "FailPrimaryAssignmentInsert"
            BEFORE INSERT ON "TeacherAssignments"
            BEGIN SELECT RAISE(ABORT, 'test failure'); END;
            """);

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(data, primary: true));

        Assert.Empty(await _db.PrimaryClassroomAssignmentGroups.ToListAsync());
        Assert.Empty(await _db.TeacherAssignments.ToListAsync());
    }

    [Fact]
    public async Task PrimaryGroupCompositeForeignKey_ShouldRejectMismatchedTeacher()
    {
        var data = await SeedAsync(weeklyHours: 5, gradeNumber: 4);
        var secondTeacher = new Teacher(
            data.School.Id, $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد دوم", "آزمایشی", "محمد", TeacherGender.Male);
        _db.Teachers.Add(secondTeacher);
        var group = new PrimaryClassroomAssignmentGroup(
            data.AcademicYear.Id, data.Section.Id, data.Teacher.Id);
        _db.PrimaryClassroomAssignmentGroups.Add(group);
        await _db.SaveChangesAsync();

        _db.TeacherAssignments.Add(new TeacherAssignment(
            data.AcademicYear.Id, data.Section.Id, data.GradeSubject.Id,
            secondTeacher.Id, group.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
    }

    [Fact]
    public async Task PrimaryGroupCompositeForeignKey_ShouldRejectMismatchedAcademicYear()
    {
        var data = await SeedAsync(weeklyHours: 5, gradeNumber: 4);
        var otherYear = new AcademicYear(
            data.School.Id, "۱۴۰۶",
            new DateOnly(2027, 3, 21), new DateOnly(2028, 3, 20));
        _db.AcademicYears.Add(otherYear);
        var group = new PrimaryClassroomAssignmentGroup(
            data.AcademicYear.Id, data.Section.Id, data.Teacher.Id);
        _db.PrimaryClassroomAssignmentGroups.Add(group);
        await _db.SaveChangesAsync();

        _db.TeacherAssignments.Add(new TeacherAssignment(
            otherYear.Id, data.Section.Id, data.GradeSubject.Id,
            data.Teacher.Id, group.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
    }

    [Fact]
    public async Task PrimaryGroupCompositeForeignKey_ShouldRejectMismatchedSection()
    {
        var data = await SeedAsync(weeklyHours: 5, gradeNumber: 4);
        var otherSection = new ClassSection(
            data.AcademicYear.Id, data.Section.GradeId, "ب");
        _db.ClassSections.Add(otherSection);
        var group = new PrimaryClassroomAssignmentGroup(
            data.AcademicYear.Id, data.Section.Id, data.Teacher.Id);
        _db.PrimaryClassroomAssignmentGroups.Add(group);
        await _db.SaveChangesAsync();

        _db.TeacherAssignments.Add(new TeacherAssignment(
            data.AcademicYear.Id, otherSection.Id, data.GradeSubject.Id,
            data.Teacher.Id, group.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
    }

    private async Task<List<TeacherAssignmentResponse>> AssignAsync(
        TestData data, bool primary)
    {
        if (primary)
            return await _service.CreatePrimaryClassroomAssignmentsAsync(
                data.School.Id, data.Teacher.Id,
                new(data.AcademicYear.Id, data.Section.Id, data.Curriculum.Id));

        await _service.AddSpecialtyAsync(
            data.School.Id, data.Teacher.Id, new(data.Subject.Id));
        var result = await _service.CreateAssignmentAsync(
            data.School.Id, data.Teacher.Id,
            new(data.AcademicYear.Id, data.Section.Id, data.GradeSubject.Id));
        return [result];
    }

    private async Task<TestData> SeedAsync(
        int weeklyHours, int gradeNumber = 4, string curriculumYear = "۱۴۰۵")
    {
        var school = new School("مکتب آزمایشی");
        _db.Schools.Add(school);
        await _db.SaveChangesAsync();

        var year = new AcademicYear(
            school.Id,
            "۱۴۰۵",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));

        year.Activate();
        _db.AcademicYears.Add(year);

        var grade = new Grade(gradeNumber, $"صنف {gradeNumber}");
        _db.Grades.Add(grade);
        await _db.SaveChangesAsync();

        var section = new ClassSection(
            year.Id,
            grade.Id,
            "الف");

        var curriculum = new CurriculumPlan(
            "نصاب آزمایشی",
            curriculumYear);
        curriculum.ApproveAndActivate();

        var subject = new Subject(
            $"TEST-{Guid.NewGuid():N}",
            "مضمون آزمایشی");

        _db.ClassSections.Add(section);
        _db.CurriculumPlans.Add(curriculum);
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        var gradeSubject = new GradeSubject(
            curriculum.Id,
            subject.Id,
            grade.GradeNumber,
            weeklyHours);

        var teacher = new Teacher(
            school.Id,
            $"TCH-{Guid.NewGuid():N}"[..20],
            "استاد",
            "آزمایشی",
            "محمد",
            TeacherGender.Male);

        _db.GradeSubjects.Add(gradeSubject);
        _db.Teachers.Add(teacher);
        await _db.SaveChangesAsync();

        return new TestData(
            school,
            year,
            section,
            curriculum,
            subject,
            gradeSubject,
            teacher);
    }

    private sealed record TestData(
        School School,
        AcademicYear AcademicYear,
        ClassSection Section,
        CurriculumPlan Curriculum,
        Subject Subject,
        GradeSubject GradeSubject,
        Teacher Teacher);
}
