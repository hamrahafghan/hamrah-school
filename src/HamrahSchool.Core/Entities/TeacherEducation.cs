namespace HamrahSchool.Core.Entities;

public class TeacherEducation
{
    public Guid Id { get; private set; }

    public Guid TeacherId { get; private set; }

    public string Degree { get; private set; } = string.Empty;

    public string FieldOfStudy { get; private set; } = string.Empty;

    public string InstitutionName { get; private set; } = string.Empty;

    public int GraduationYear { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private TeacherEducation()
    {
    }

    public TeacherEducation(
        Guid teacherId,
        string degree,
        string fieldOfStudy,
        string institutionName,
        int graduationYear)
    {
        ValidateTeacherId(teacherId);

        ValidateRequiredText(degree, 100, "مدرک تحصیلی");
        ValidateRequiredText(fieldOfStudy, 150, "رشته تحصیلی");
        ValidateRequiredText(institutionName, 200, "نام مؤسسه تحصیلی");
        ValidateGraduationYear(graduationYear);

        Id = Guid.NewGuid();
        TeacherId = teacherId;
        Degree = degree.Trim();
        FieldOfStudy = fieldOfStudy.Trim();
        InstitutionName = institutionName.Trim();
        GraduationYear = graduationYear;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void UpdateDetails(
        string degree,
        string fieldOfStudy,
        string institutionName,
        int graduationYear)
    {
        ValidateRequiredText(degree, 100, "مدرک تحصیلی");
        ValidateRequiredText(fieldOfStudy, 150, "رشته تحصیلی");
        ValidateRequiredText(institutionName, 200, "نام مؤسسه تحصیلی");
        ValidateGraduationYear(graduationYear);

        Degree = degree.Trim();
        FieldOfStudy = fieldOfStudy.Trim();
        InstitutionName = institutionName.Trim();
        GraduationYear = graduationYear;
    }

    private static void ValidateTeacherId(Guid teacherId)
    {
        if (teacherId == Guid.Empty)
            throw new ArgumentException("شناسه استاد معتبر نیست.");
    }

    private static void ValidateRequiredText(
        string value,
        int maxLength,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{fieldName} الزامی است.");

        if (value.Trim().Length > maxLength)
            throw new ArgumentException(
                $"{fieldName} نمی‌تواند بیشتر از {maxLength} حرف باشد.");
    }

    private static void ValidateGraduationYear(int graduationYear)
    {
        var currentYear =
            new System.Globalization.PersianCalendar()
                .GetYear(DateTime.UtcNow);

        if (graduationYear < 1300 || graduationYear > currentYear + 1)
            throw new ArgumentOutOfRangeException(
                nameof(graduationYear),
                "سال فراغت معتبر نیست.");
    }
}
