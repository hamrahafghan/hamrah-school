using System.ComponentModel.DataAnnotations;
using HamrahSchool.API.Contracts.Teachers;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;

namespace HamrahSchool.Tests;

public class TeacherTests
{
    private static Teacher CreateTeacher()
    {
        return new Teacher(
            Guid.NewGuid(),
            "TCH-0001",
            "احمد",
            "احمدی",
            "محمد",
            TeacherGender.Male);
    }

    [Fact]
    public void CreateTeacher_WithValidData_ShouldCreateActiveTeacher()
    {
        var schoolId = Guid.NewGuid();

        var teacher = new Teacher(
            schoolId,
            "TCH-0001",
            "احمد",
            "احمدی",
            "محمد",
            TeacherGender.Male);

        Assert.NotEqual(Guid.Empty, teacher.Id);
        Assert.Equal(schoolId, teacher.SchoolId);
        Assert.Equal("TCH-0001", teacher.TeacherNumber);
        Assert.Equal("احمد", teacher.FirstName);
        Assert.Equal("احمدی", teacher.LastName);
        Assert.Equal("محمد", teacher.FatherName);
        Assert.Equal(TeacherGender.Male, teacher.Gender);
        Assert.True(teacher.IsActive);
        Assert.NotEqual(default, teacher.CreatedAtUtc);
    }

    [Fact]
    public void CreateTeacher_WithEmptySchoolId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new Teacher(
                Guid.Empty,
                "TCH-0001",
                "احمد",
                "احمدی",
                "محمد",
                TeacherGender.Male));
    }

    [Fact]
    public void CreateTeacher_WithEmptyTeacherNumber_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new Teacher(
                Guid.NewGuid(),
                " ",
                "احمد",
                "احمدی",
                "محمد",
                TeacherGender.Male));
    }

    [Fact]
    public void CreateTeacher_WithLongTeacherNumber_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new Teacher(
                Guid.NewGuid(),
                new string('A', 21),
                "احمد",
                "احمدی",
                "محمد",
                TeacherGender.Male));
    }

    [Theory]
    [InlineData("", "احمدی", "محمد")]
    [InlineData("احمد", "", "محمد")]
    [InlineData("احمد", "احمدی", "")]
    public void CreateTeacher_WithMissingRequiredName_ShouldThrowException(
        string firstName,
        string lastName,
        string fatherName)
    {
        Assert.Throws<ArgumentException>(() =>
            new Teacher(
                Guid.NewGuid(),
                "TCH-0001",
                firstName,
                lastName,
                fatherName,
                TeacherGender.Male));
    }

    [Fact]
    public void CreateTeacher_WithInvalidGender_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new Teacher(
                Guid.NewGuid(),
                "TCH-0001",
                "احمد",
                "احمدی",
                "محمد",
                (TeacherGender)99));
    }

    [Fact]
    public void UpdatePersonalInfo_WithFutureBirthDate_ShouldThrowException()
    {
        var teacher = CreateTeacher();
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        Assert.Throws<ArgumentException>(() =>
            teacher.UpdatePersonalInfo(
                "احمد",
                "احمدی",
                "محمد",
                null,
                TeacherGender.Male,
                futureDate,
                null,
                null,
                null,
                null));
    }

    [Fact]
    public void UpdatePersonalInfo_WithNullOptionalFields_ShouldSucceed()
    {
        var teacher = CreateTeacher();

        teacher.UpdatePersonalInfo(
            "احمد",
            "احمدی",
            "محمد",
            null,
            TeacherGender.Male,
            null,
            null,
            null,
            null,
            null);

        Assert.Null(teacher.GrandfatherName);
        Assert.Null(teacher.DateOfBirth);
        Assert.Null(teacher.NationalId);
        Assert.Null(teacher.PhoneNumber);
        Assert.Null(teacher.PermanentAddress);
        Assert.Null(teacher.CurrentAddress);
    }

    [Fact]
    public void UpdatePersonalInfo_WithValidFemaleGender_ShouldSucceed()
    {
        var teacher = CreateTeacher();

        teacher.UpdatePersonalInfo(
            "فاطمه",
            "محمدی",
            "علی",
            null,
            TeacherGender.Female,
            null,
            null,
            null,
            null,
            null);

        Assert.Equal(TeacherGender.Female, teacher.Gender);
        Assert.Equal("فاطمه", teacher.FirstName);
    }

    [Fact]
    public void UpdatePersonalInfo_WithInvalidGender_ShouldThrowException()
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentException>(() =>
            teacher.UpdatePersonalInfo(
                "احمد",
                "احمدی",
                "محمد",
                null,
                (TeacherGender)99,
                null,
                null,
                null,
                null,
                null));
    }

    [Fact]
    public void UpdatePersonalInfo_WithLongNationalId_ShouldThrowException()
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentException>(() =>
            teacher.UpdatePersonalInfo(
                "احمد",
                "احمدی",
                "محمد",
                null,
                TeacherGender.Male,
                null,
                new string('1', 51),
                null,
                null,
                null));
    }

    [Fact]
    public void UpdatePersonalInfo_WithLongPhoneNumber_ShouldThrowException()
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentException>(() =>
            teacher.UpdatePersonalInfo(
                "احمد",
                "احمدی",
                "محمد",
                null,
                TeacherGender.Male,
                null,
                null,
                new string('1', 31),
                null,
                null));
    }

    [Fact]
    public void UpdatePersonalInfo_WithWhitespaceOptionalFields_ShouldNormalizeToNull()
    {
        var teacher = CreateTeacher();

        teacher.UpdatePersonalInfo(
            "احمد",
            "احمدی",
            "محمد",
            "   ",
            TeacherGender.Male,
            null,
            "   ",
            "   ",
            "   ",
            "   ");

        Assert.Null(teacher.GrandfatherName);
        Assert.Null(teacher.NationalId);
        Assert.Null(teacher.PhoneNumber);
        Assert.Null(teacher.PermanentAddress);
        Assert.Null(teacher.CurrentAddress);
    }

    [Fact]
    public void UpdatePersonalInfo_WithWhitespaceRequiredName_ShouldThrowException()
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentException>(() =>
            teacher.UpdatePersonalInfo(
                "   ",
                "احمدی",
                "محمد",
                null,
                TeacherGender.Male,
                null,
                null,
                null,
                null,
                null));
    }

    [Fact]
    public void CreateTeacher_ShouldHaveDefaultWeeklyTeachingHoursOf30()
    {
        var teacher = CreateTeacher();

        Assert.Equal(30, teacher.WeeklyTeachingHours);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(36)]
    public void SetWeeklyTeachingHours_WithValidValue_ShouldSucceed(int hours)
    {
        var teacher = CreateTeacher();

        teacher.SetWeeklyTeachingHours(hours);

        Assert.Equal(hours, teacher.WeeklyTeachingHours);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(37)]
    [InlineData(40)]
    public void SetWeeklyTeachingHours_WithInvalidValue_ShouldThrowException(int hours)
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            teacher.SetWeeklyTeachingHours(hours));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(24, true)]
    [InlineData(30, true)]
    [InlineData(36, true)]
    [InlineData(37, false)]
    [InlineData(40, false)]
    public void TeacherCapacityApiValidation_ShouldMatchDomain(
        int hours,
        bool expectedValid)
    {
        var teacher = CreateTeacher();
        var domainValid = true;

        try
        {
            teacher.SetWeeklyTeachingHours(hours);
        }
        catch (ArgumentOutOfRangeException)
        {
            domainValid = false;
        }

        var createRequest = new CreateTeacherRequest(
            "احمد",
            "احمدی",
            "محمد",
            null,
            TeacherGender.Male,
            null,
            null,
            null,
            null,
            null,
            hours);
        var updateRequest = new UpdateTeacherRequest(
            "احمد",
            "احمدی",
            "محمد",
            null,
            TeacherGender.Male,
            null,
            null,
            null,
            null,
            null,
            hours);

        Assert.Equal(expectedValid, domainValid);
        Assert.Equal(expectedValid, IsApiRequestValid(createRequest));
        Assert.Equal(expectedValid, IsApiRequestValid(updateRequest));
    }

    private static bool IsApiRequestValid(object request)
    {
        return Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            new List<ValidationResult>(),
            validateAllProperties: true);
    }

    [Fact]
    public void Deactivate_ShouldSetIsActiveToFalse()
    {
        var teacher = CreateTeacher();

        teacher.Deactivate();

        Assert.False(teacher.IsActive);
    }

    [Fact]
    public void Activate_ShouldSetIsActiveToTrue()
    {
        var teacher = CreateTeacher();
        teacher.Deactivate();

        teacher.Activate();

        Assert.True(teacher.IsActive);
    }

    [Fact]
    public void ChangePhoto_WithValidPath_ShouldUpdatePhotoPath()
    {
        var teacher = CreateTeacher();

        teacher.ChangePhoto("teachers/photos/TCH-0001.jpg");

        Assert.Equal(
            "teachers/photos/TCH-0001.jpg",
            teacher.PhotoPath);
    }

    [Fact]
    public void ChangePhoto_WithLongPath_ShouldThrowException()
    {
        var teacher = CreateTeacher();

        Assert.Throws<ArgumentException>(() =>
            teacher.ChangePhoto(new string('A', 501)));
    }
}
