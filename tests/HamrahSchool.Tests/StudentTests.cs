using HamrahSchool.Core.Entities;

namespace HamrahSchool.Tests;

public class StudentTests
{
    [Fact]
    public void CreateStudent_WithValidData_ShouldCreateActiveStudent()
    {
        var student = new Student(" احمد ", " محمد ");

        Assert.NotEqual(Guid.Empty, student.Id);
        Assert.Equal("احمد", student.Name);
        Assert.Equal("محمد", student.FatherName);
        Assert.True(student.IsActive);
        Assert.NotEqual(default, student.CreatedAtUtc);
    }

    [Theory]
    [InlineData("", "محمد")]
    [InlineData("احمد", "")]
    [InlineData(" ", "محمد")]
    [InlineData("احمد", "   ")]
    public void CreateStudent_WithMissingRequiredName_ShouldThrowException(
        string name,
        string fatherName)
    {
        Assert.Throws<ArgumentException>(() =>
            new Student(name, fatherName));
    }

    [Fact]
    public void CreateStudent_WithLongName_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new Student(new string('ا', 151), "محمد"));
    }

    [Fact]
    public void UpdateCardInformation_ShouldNormalizeOptionalFields()
    {
        var student = new Student("احمد", "محمد");

        student.UpdateCardInformation(
            " پدرکلان ",
            " مادر ",
            null,
            null,
            " هرات ",
            null,
            "   ",
            "ذکور",
            "افغان",
            "اسلام",
            null,
            null,
            " آدرس فعلی ",
            null);

        Assert.Equal("پدرکلان", student.GrandfatherName);
        Assert.Equal("مادر", student.MotherName);
        Assert.Equal("هرات", student.Province);
        Assert.Null(student.District);
        Assert.Null(student.Village);
        Assert.Equal("ذکور", student.Gender);
        Assert.Equal("آدرس فعلی", student.CurrentAddress);
    }

    [Fact]
    public void UpdateCloseRelatives_ShouldNormalizeAllFields()
    {
        var student = new Student("احمد", "محمد");

        student.UpdateCloseRelatives(
            " برادر ",
            " کاکا ",
            " ماما ",
            " پسر کاکا ",
            " پسر ماما ");

        Assert.Equal("برادر", student.BrotherName);
        Assert.Equal("کاکا", student.PaternalUncleName);
        Assert.Equal("ماما", student.MaternalUncleName);
        Assert.Equal("پسر کاکا", student.PaternalCousinName);
        Assert.Equal("پسر ماما", student.MaternalCousinName);
    }

    [Fact]
    public void UpdateCloseRelatives_WithEmptyValues_ShouldClearAllFields()
    {
        var student = new Student("احمد", "محمد");

        student.UpdateCloseRelatives(
            "برادر",
            "کاکا",
            "ماما",
            "پسر کاکا",
            "پسر ماما");

        student.UpdateCloseRelatives(
            null,
            "",
            "   ",
            null,
            "");

        Assert.Null(student.BrotherName);
        Assert.Null(student.PaternalUncleName);
        Assert.Null(student.MaternalUncleName);
        Assert.Null(student.PaternalCousinName);
        Assert.Null(student.MaternalCousinName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void UpdateCloseRelatives_WithAnyFieldLongerThan150Characters_ShouldThrow(
        int invalidFieldIndex)
    {
        var student = new Student("احمد", "محمد");
        var longValue = new string('ا', 151);

        var values = new string?[]
        {
            "برادر",
            "کاکا",
            "ماما",
            "پسر کاکا",
            "پسر ماما"
        };

        values[invalidFieldIndex] = longValue;

        Assert.Throws<ArgumentException>(() =>
            student.UpdateCloseRelatives(
                values[0],
                values[1],
                values[2],
                values[3],
                values[4]));
    }

    [Fact]
    public void UpdateCloseRelatives_ShouldValidateAllFieldsBeforeChangingAnyValue()
    {
        var student = new Student("احمد", "محمد");

        student.UpdateCloseRelatives(
            "برادر قبلی",
            "کاکای قبلی",
            "مامای قبلی",
            "پسر کاکای قبلی",
            "پسر مامای قبلی");

        Assert.Throws<ArgumentException>(() =>
            student.UpdateCloseRelatives(
                "برادر جدید",
                "کاکای جدید",
                "مامای جدید",
                "پسر کاکای جدید",
                new string('ا', 151)));

        Assert.Equal("برادر قبلی", student.BrotherName);
        Assert.Equal("کاکای قبلی", student.PaternalUncleName);
        Assert.Equal("مامای قبلی", student.MaternalUncleName);
        Assert.Equal("پسر کاکای قبلی", student.PaternalCousinName);
        Assert.Equal("پسر مامای قبلی", student.MaternalCousinName);
    }

    [Fact]
    public void DeactivateAndActivate_ShouldChangeStudentStatus()
    {
        var student = new Student("احمد", "محمد");

        student.Deactivate();
        Assert.False(student.IsActive);

        student.Activate();
        Assert.True(student.IsActive);
    }
}

public class StudentSchoolRecordTests
{
    private static StudentSchoolRecord CreateRecord()
    {
        return new StudentSchoolRecord(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "STD-0001",
            null,
            new DateOnly(2026, 3, 21));
    }

    [Fact]
    public void CreateRecord_WithValidData_ShouldCreateActiveRecord()
    {
        var studentId = Guid.NewGuid();
        var schoolId = Guid.NewGuid();

        var record = new StudentSchoolRecord(
            studentId,
            schoolId,
            " STD-0001 ",
            " 12345 ",
            new DateOnly(2026, 3, 21));

        Assert.NotEqual(Guid.Empty, record.Id);
        Assert.Equal(studentId, record.StudentId);
        Assert.Equal(schoolId, record.SchoolId);
        Assert.Equal("STD-0001", record.StudentNumber);
        Assert.Equal("12345", record.FoundationNumber);
        Assert.Equal(StudentSchoolRecordStatus.Active, record.Status);
        Assert.NotEqual(default, record.CreatedAtUtc);
    }

    [Fact]
    public void CreateRecord_WithEmptyStudentId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentSchoolRecord(
                Guid.Empty,
                Guid.NewGuid(),
                "STD-0001",
                null,
                new DateOnly(2026, 3, 21)));
    }

    [Fact]
    public void CreateRecord_WithEmptySchoolId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentSchoolRecord(
                Guid.NewGuid(),
                Guid.Empty,
                "STD-0001",
                null,
                new DateOnly(2026, 3, 21)));
    }

    [Fact]
    public void CreateRecord_WithEmptyStudentNumber_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentSchoolRecord(
                Guid.NewGuid(),
                Guid.NewGuid(),
                " ",
                null,
                new DateOnly(2026, 3, 21)));
    }

    [Fact]
    public void CreateRecord_WithDefaultAdmissionDate_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentSchoolRecord(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "STD-0001",
                null,
                default));
    }

    [Fact]
    public void CreateRecord_WithLongFoundationNumber_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentSchoolRecord(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "STD-0001",
                new string('1', 101),
                new DateOnly(2026, 3, 21)));
    }

    [Fact]
    public void UpdateFoundationNumber_ShouldNormalizeValue()
    {
        var record = CreateRecord();

        record.UpdateFoundationNumber(" 54321 ");

        Assert.Equal("54321", record.FoundationNumber);
        Assert.NotNull(record.UpdatedAtUtc);
    }

    [Fact]
    public void UpdateFoundationNumber_WithEmptyValue_ShouldSetNull()
    {
        var record = CreateRecord();
        record.UpdateFoundationNumber("12345");

        record.UpdateFoundationNumber(" ");

        Assert.Null(record.FoundationNumber);
    }

    [Fact]
    public void ChangeStatus_WithValidStatus_ShouldUpdateStatus()
    {
        var record = CreateRecord();

        record.ChangeStatus(StudentSchoolRecordStatus.Absent);

        Assert.Equal(StudentSchoolRecordStatus.Absent, record.Status);
        Assert.NotNull(record.UpdatedAtUtc);
    }

    [Fact]
    public void ChangeStatus_WithInvalidStatus_ShouldThrowException()
    {
        var record = CreateRecord();

        Assert.Throws<ArgumentException>(() =>
            record.ChangeStatus((StudentSchoolRecordStatus)99));
    }
}

public class StudentEnrollmentTests
{
    private static StudentEnrollment CreateEnrollment()
    {
        return new StudentEnrollment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());
    }

    [Fact]
    public void CreateEnrollment_WithValidData_ShouldCreateActiveEnrollment()
    {
        var recordId = Guid.NewGuid();
        var academicYearId = Guid.NewGuid();
        var classSectionId = Guid.NewGuid();

        var enrollment = new StudentEnrollment(
            recordId,
            academicYearId,
            classSectionId);

        Assert.NotEqual(Guid.Empty, enrollment.Id);
        Assert.Equal(recordId, enrollment.StudentSchoolRecordId);
        Assert.Equal(academicYearId, enrollment.AcademicYearId);
        Assert.Equal(classSectionId, enrollment.ClassSectionId);
        Assert.Equal(EnrollmentStatus.Active, enrollment.Status);
        Assert.NotEqual(default, enrollment.EnrolledAtUtc);
        Assert.Null(enrollment.EndedAtUtc);
    }

    [Fact]
    public void CreateEnrollment_WithEmptyRecordId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentEnrollment(
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid()));
    }

    [Fact]
    public void CreateEnrollment_WithEmptyAcademicYearId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentEnrollment(
                Guid.NewGuid(),
                Guid.Empty,
                Guid.NewGuid()));
    }

    [Fact]
    public void CreateEnrollment_WithEmptyClassSectionId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentEnrollment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty));
    }

    [Theory]
    [InlineData(EnrollmentStatus.Completed)]
    [InlineData(EnrollmentStatus.Transferred)]
    [InlineData(EnrollmentStatus.Withdrawn)]
    [InlineData(EnrollmentStatus.Graduated)]
    public void CloseEnrollment_ShouldSetStatusAndEndDate(
        EnrollmentStatus expectedStatus)
    {
        var enrollment = CreateEnrollment();

        switch (expectedStatus)
        {
            case EnrollmentStatus.Completed:
                enrollment.Complete();
                break;
            case EnrollmentStatus.Transferred:
                enrollment.Transfer();
                break;
            case EnrollmentStatus.Withdrawn:
                enrollment.Withdraw();
                break;
            case EnrollmentStatus.Graduated:
                enrollment.Graduate();
                break;
        }

        Assert.Equal(expectedStatus, enrollment.Status);
        Assert.NotNull(enrollment.EndedAtUtc);
    }

    [Fact]
    public void CompleteEnrollment_Twice_ShouldThrowException()
    {
        var enrollment = CreateEnrollment();

        enrollment.Complete();

        Assert.Throws<InvalidOperationException>(() =>
            enrollment.Complete());
    }

    [Fact]
    public void WithdrawEnrollment_AfterCompletion_ShouldThrowException()
    {
        var enrollment = CreateEnrollment();

        enrollment.Complete();

        Assert.Throws<InvalidOperationException>(() =>
            enrollment.Withdraw());
    }
}
