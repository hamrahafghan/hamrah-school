using HamrahSchool.Core.Entities;

namespace HamrahSchool.Tests;

public class TeacherSubjectSpecialtyTests
{
    [Fact]
    public void Create_WithValidIds_ShouldCreateActiveSpecialty()
    {
        var teacherId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();

        var specialty = new TeacherSubjectSpecialty(teacherId, subjectId);

        Assert.NotEqual(Guid.Empty, specialty.Id);
        Assert.Equal(teacherId, specialty.TeacherId);
        Assert.Equal(subjectId, specialty.SubjectId);
        Assert.True(specialty.IsActive);
        Assert.NotEqual(default, specialty.CreatedAtUtc);
    }

    [Fact]
    public void Create_WithEmptyTeacherId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherSubjectSpecialty(Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptySubjectId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherSubjectSpecialty(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Deactivate_ShouldSetIsActiveToFalse()
    {
        var specialty = new TeacherSubjectSpecialty(
            Guid.NewGuid(), Guid.NewGuid());

        specialty.Deactivate();

        Assert.False(specialty.IsActive);
    }

    [Fact]
    public void Activate_ShouldSetIsActiveToTrue()
    {
        var specialty = new TeacherSubjectSpecialty(
            Guid.NewGuid(), Guid.NewGuid());

        specialty.Deactivate();
        specialty.Activate();

        Assert.True(specialty.IsActive);
    }
}

public class TeacherAssignmentTests
{
    [Fact]
    public void Create_WithValidIds_ShouldCreateActiveAssignment()
    {
        var academicYearId = Guid.NewGuid();
        var classSectionId = Guid.NewGuid();
        var gradeSubjectId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();

        var assignment = new TeacherAssignment(
            academicYearId,
            classSectionId,
            gradeSubjectId,
            teacherId);

        Assert.NotEqual(Guid.Empty, assignment.Id);
        Assert.Equal(academicYearId, assignment.AcademicYearId);
        Assert.Equal(classSectionId, assignment.ClassSectionId);
        Assert.Equal(gradeSubjectId, assignment.GradeSubjectId);
        Assert.Equal(teacherId, assignment.TeacherId);
        Assert.True(assignment.IsActive);
        Assert.NotEqual(default, assignment.CreatedAtUtc);
    }

    [Fact]
    public void Create_WithEmptyAcademicYearId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherAssignment(
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyClassSectionId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherAssignment(
                Guid.NewGuid(),
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyGradeSubjectId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherAssignment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty,
                Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyTeacherId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TeacherAssignment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty));
    }

    [Fact]
    public void Deactivate_ShouldSetIsActiveToFalse()
    {
        var assignment = new TeacherAssignment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        assignment.Deactivate();

        Assert.False(assignment.IsActive);
    }
}
