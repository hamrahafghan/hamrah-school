namespace HamrahSchool.Core.Entities;

public enum StudentSchoolRecordStatus
{
    Active = 1,
    Absent = 2,
    Withdrawn = 3,
    Transferred = 4,
    Graduated = 5,
    Dismissed = 6
}

public class StudentSchoolRecord
{
    public Guid Id { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid SchoolId { get; private set; }

    public string StudentNumber { get; private set; } = string.Empty;

    public string? FoundationNumber { get; private set; }

    public DateOnly AdmissionDate { get; private set; }

    public StudentSchoolRecordStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    private StudentSchoolRecord()
    {
    }

    public StudentSchoolRecord(
        Guid studentId,
        Guid schoolId,
        string studentNumber,
        string? foundationNumber,
        DateOnly admissionDate)
    {
        if (studentId == Guid.Empty)
            throw new ArgumentException("شاگرد معتبر نیست.");

        if (schoolId == Guid.Empty)
            throw new ArgumentException("مکتب معتبر نیست.");

        if (string.IsNullOrWhiteSpace(studentNumber))
            throw new ArgumentException("شماره شاگردی الزامی است.");

        if (studentNumber.Trim().Length > 30)
            throw new ArgumentException("شماره شاگردی بیش از حد طولانی است.");

        if (admissionDate == default)
            throw new ArgumentException("تاریخ شمولیت الزامی است.");

        if (!string.IsNullOrWhiteSpace(foundationNumber)
            && foundationNumber.Trim().Length > 100)
        {
            throw new ArgumentException("شماره اساس بیش از حد طولانی است.");
        }

        Id = Guid.NewGuid();
        StudentId = studentId;
        SchoolId = schoolId;
        StudentNumber = studentNumber.Trim();
        FoundationNumber = Normalize(foundationNumber);
        AdmissionDate = admissionDate;
        Status = StudentSchoolRecordStatus.Active;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void UpdateFoundationNumber(string? foundationNumber)
    {
        if (!string.IsNullOrWhiteSpace(foundationNumber)
            && foundationNumber.Trim().Length > 100)
        {
            throw new ArgumentException("شماره اساس بیش از حد طولانی است.");
        }

        FoundationNumber = Normalize(foundationNumber);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ChangeStatus(StudentSchoolRecordStatus newStatus)
    {
        if (!Enum.IsDefined(newStatus))
            throw new ArgumentException("وضعیت پرونده معتبر نیست.");

        if (!CanChangeStatus(Status, newStatus))
        {
            throw new InvalidOperationException(
                $"تغییر وضعیت پرونده از {Status} به {newStatus} مجاز نیست.");
        }

        Status = newStatus;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private static bool CanChangeStatus(
        StudentSchoolRecordStatus currentStatus,
        StudentSchoolRecordStatus newStatus)
    {
        return (currentStatus, newStatus) switch
        {
            (StudentSchoolRecordStatus.Active,
                StudentSchoolRecordStatus.Absent) => true,

            (StudentSchoolRecordStatus.Active,
                StudentSchoolRecordStatus.Withdrawn) => true,

            (StudentSchoolRecordStatus.Active,
                StudentSchoolRecordStatus.Graduated) => true,

            (StudentSchoolRecordStatus.Absent,
                StudentSchoolRecordStatus.Active) => true,

            (StudentSchoolRecordStatus.Absent,
                StudentSchoolRecordStatus.Dismissed) => true,

            (StudentSchoolRecordStatus.Withdrawn,
                StudentSchoolRecordStatus.Active) => true,

            // انتقال فقط از طریق روند رسمی انتقال انجام می‌شود.
            // پرونده فارغ‌التحصیل یا منفصل دوباره فعال نمی‌شود.
            _ => false
        };
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim();
    }
}
