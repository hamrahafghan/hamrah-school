using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public class Teacher
{
    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public string TeacherNumber { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string FatherName { get; private set; } = string.Empty;
    public string? GrandfatherName { get; private set; }
    public TeacherGender Gender { get; private set; }
    public DateOnly? DateOfBirth { get; private set; }
    public string? NationalId { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string? PermanentAddress { get; private set; }
    public string? CurrentAddress { get; private set; }
    public string? PhotoPath { get; private set; }
    public int WeeklyTeachingHours { get; private set; } = 30;
    public bool HasPrimaryClassroomQualification { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private Teacher()
    {
    }

    public Teacher(
        Guid schoolId,
        string teacherNumber,
        string firstName,
        string lastName,
        string fatherName,
        TeacherGender gender)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب معتبر نیست.");

        if (string.IsNullOrWhiteSpace(teacherNumber))
            throw new ArgumentException("شماره استاد الزامی است.");

        if (teacherNumber.Trim().Length > 20)
            throw new ArgumentException("شماره استاد بیش از حد طولانی است.");

        ValidateRequiredName(firstName, "نام استاد");
        ValidateRequiredName(lastName, "تخلص استاد");
        ValidateRequiredName(fatherName, "نام پدر استاد");
        ValidateGender(gender);

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        TeacherNumber = teacherNumber.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        FatherName = fatherName.Trim();
        Gender = gender;

        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void SetPrimaryClassroomQualification(bool isQualified)
    {
        HasPrimaryClassroomQualification = isQualified;
    }

    public void SetWeeklyTeachingHours(int hours)
    {
        // Timetable interprets each unit as one 45-minute lesson session.
        if (hours is < 3 or > 36)
            throw new ArgumentOutOfRangeException(
                nameof(hours),
                "ظرفیت تدریس هفتگی استاد باید بین ۳ تا ۳۶ جلسه ۴۵ دقیقه‌ای باشد.");

        WeeklyTeachingHours = hours;
    }

    public void UpdatePersonalInfo(
        string firstName,
        string lastName,
        string fatherName,
        string? grandfatherName,
        TeacherGender gender,
        DateOnly? dateOfBirth,
        string? nationalId,
        string? phoneNumber,
        string? permanentAddress,
        string? currentAddress)
    {
        ValidateRequiredName(firstName, "نام استاد");
        ValidateRequiredName(lastName, "تخلص استاد");
        ValidateRequiredName(fatherName, "نام پدر استاد");
        ValidateGender(gender);

        if (dateOfBirth.HasValue &&
            dateOfBirth.Value > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new ArgumentException(
                "تاریخ تولد نمی‌تواند در آینده باشد.");
        }

        ValidateOptionalLength(grandfatherName, 100, "نام پدرکلان");
        ValidateOptionalLength(nationalId, 50, "شماره تذکره");
        ValidateOptionalLength(phoneNumber, 30, "شماره تماس");
        ValidateOptionalLength(permanentAddress, 500, "آدرس اصلی");
        ValidateOptionalLength(currentAddress, 500, "آدرس فعلی");

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        FatherName = fatherName.Trim();
        GrandfatherName = Normalize(grandfatherName);
        Gender = gender;
        DateOfBirth = dateOfBirth;
        NationalId = Normalize(nationalId);
        PhoneNumber = Normalize(phoneNumber);
        PermanentAddress = Normalize(permanentAddress);
        CurrentAddress = Normalize(currentAddress);
    }

    public void ChangePhoto(string? photoPath)
    {
        ValidateOptionalLength(photoPath, 500, "مسیر عکس");
        PhotoPath = Normalize(photoPath);
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }

    private static void ValidateRequiredName(
        string value,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{fieldName} الزامی است.");

        if (value.Trim().Length > 100)
            throw new ArgumentException(
                $"{fieldName} نمی‌تواند بیشتر از ۱۰۰ حرف باشد.");
    }

    private static void ValidateGender(TeacherGender gender)
    {
        if (!Enum.IsDefined(gender))
            throw new ArgumentException("جنسیت استاد معتبر نیست.");
    }

    private static void ValidateOptionalLength(
        string? value,
        int maxLength,
        string fieldName)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            value.Trim().Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} نمی‌تواند بیشتر از {maxLength} حرف باشد.");
        }
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
