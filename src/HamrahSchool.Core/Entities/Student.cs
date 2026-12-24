namespace HamrahSchool.Core.Entities;

public class Student
{
    public Guid Id { get; private set; }

    // مشخصات اصلی
    public string Name { get; private set; } = string.Empty;
    public string FatherName { get; private set; } = string.Empty;
    public string? GrandfatherName { get; private set; }
    public string? MotherName { get; private set; }

    // مشخصات تولد
    public string? BirthDate { get; private set; }
    public string? BirthYear { get; private set; }
    public string? BirthPlace { get; private set; }

    // مشخصات جغرافیایی
    public string? Province { get; private set; }
    public string? District { get; private set; }
    public string? Village { get; private set; }

    // مشخصات فردی
    public string? Gender { get; private set; }
    public string? Nationality { get; private set; }
    public string? Religion { get; private set; }
    public string? MotherTongue { get; private set; }
    public string? FatherTongue { get; private set; }

    // اطلاعات خانواده
    public string? FatherOccupation { get; private set; }
    public string? FatherEducationLevel { get; private set; }
    public string? FatherTazkiraNumber { get; private set; }

    // اقارب نزدیک
    public string? BrotherName { get; private set; }
    public string? PaternalUncleName { get; private set; }
    public string? MaternalUncleName { get; private set; }
    public string? PaternalCousinName { get; private set; }
    public string? MaternalCousinName { get; private set; }

    // اطلاعات سرپرست
    public string? GuardianName { get; private set; }
    public string? GuardianPhone { get; private set; }

    // اسناد هویتی
    public string? StudentTazkiraNumber { get; private set; }

    // آدرس
    public string? CurrentAddress { get; private set; }
    public string? PermanentAddress { get; private set; }

    // اطلاعات صحی و عکس
    public string? HealthStatus { get; private set; }
    public string? PhotoPath { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private Student()
    {
    }

    public Student(string name, string fatherName)
    {
        SetName(name);
        SetFatherName(fatherName);

        Id = Guid.NewGuid();
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Required(name, 150, "نام شاگرد الزامی است.");
    }

    public void SetFatherName(string fatherName)
    {
        FatherName = Required(fatherName, 150, "نام پدر الزامی است.");
    }

    public void UpdatePersonalInformation(
        string? birthYear,
        string? fatherOccupation,
        string? motherTongue,
        string? fatherTongue,
        string? studentTazkiraNumber,
        string? fatherTazkiraNumber,
        string? fatherEducationLevel,
        string? healthStatus,
        string? photoPath)
    {
        BirthYear = Normalize(birthYear);
        FatherOccupation = Normalize(fatherOccupation);
        MotherTongue = Normalize(motherTongue);
        FatherTongue = Normalize(fatherTongue);
        StudentTazkiraNumber = Normalize(studentTazkiraNumber);
        FatherTazkiraNumber = Normalize(fatherTazkiraNumber);
        FatherEducationLevel = Normalize(fatherEducationLevel);
        HealthStatus = Normalize(healthStatus);
        PhotoPath = Normalize(photoPath);
    }

    public void UpdateCardInformation(
        string? grandfatherName,
        string? motherName,
        string? birthDate,
        string? birthPlace,
        string? province,
        string? district,
        string? village,
        string? gender,
        string? nationality,
        string? religion,
        string? guardianName,
        string? guardianPhone,
        string? currentAddress,
        string? permanentAddress)
    {
        GrandfatherName = Normalize(grandfatherName);
        MotherName = Normalize(motherName);
        BirthDate = Normalize(birthDate);
        BirthPlace = Normalize(birthPlace);
        Province = Normalize(province);
        District = Normalize(district);
        Village = Normalize(village);
        Gender = Normalize(gender);
        Nationality = Normalize(nationality);
        Religion = Normalize(religion);
        GuardianName = Normalize(guardianName);
        GuardianPhone = Normalize(guardianPhone);
        CurrentAddress = Normalize(currentAddress);
        PermanentAddress = Normalize(permanentAddress);
    }

    public void UpdateCloseRelatives(
        string? brotherName,
        string? paternalUncleName,
        string? maternalUncleName,
        string? paternalCousinName,
        string? maternalCousinName)
    {
        // ابتدا تمام مقادیر اعتبارسنجی و نرمال‌سازی می‌شوند.
        // تا پیش از موفقیت همه اعتبارسنجی‌ها، وضعیت موجودیت تغییر نمی‌کند.
        var normalizedBrotherName =
            NormalizeOptional(brotherName, 150, "نام برادر");

        var normalizedPaternalUncleName =
            NormalizeOptional(paternalUncleName, 150, "نام کاکا");

        var normalizedMaternalUncleName =
            NormalizeOptional(maternalUncleName, 150, "نام ماما");

        var normalizedPaternalCousinName =
            NormalizeOptional(paternalCousinName, 150, "نام پسر کاکا");

        var normalizedMaternalCousinName =
            NormalizeOptional(maternalCousinName, 150, "نام پسر ماما");

        // فقط پس از اعتبارسنجی موفق همه مقادیر، تغییرات اعمال می‌شوند.
        BrotherName = normalizedBrotherName;
        PaternalUncleName = normalizedPaternalUncleName;
        MaternalUncleName = normalizedMaternalUncleName;
        PaternalCousinName = normalizedPaternalCousinName;
        MaternalCousinName = normalizedMaternalCousinName;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string Required(
        string? value,
        int maxLength,
        string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException(errorMessage);

        var normalized = value.Trim();

        if (normalized.Length > maxLength)
            throw new ArgumentException(
                $"طول اطلاعات نمی‌تواند بیشتر از {maxLength} حرف باشد.");

        return normalized;
    }

    private static string? NormalizeOptional(
        string? value,
        int maxLength,
        string fieldName)
    {
        var normalized = Normalize(value);

        if (normalized is not null && normalized.Length > maxLength)
            throw new ArgumentException(
                $"{fieldName} نمی‌تواند بیشتر از {maxLength} حرف باشد.");

        return normalized;
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim();
    }
}
