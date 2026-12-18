namespace HamrahSchool.Core.Entities;

public enum EnrollmentStatus
{
    Active = 1,
    Completed = 2,
    Transferred = 3,
    Withdrawn = 4,
    Graduated = 5
}

public class StudentEnrollment
{
    public Guid Id { get; private set; }

    // ارتباط با پرونده اداری شاگرد در یک مکتب
    public Guid StudentSchoolRecordId { get; private set; }

    // سال تعلیمی ثبت‌نام
    public Guid AcademicYearId { get; private set; }

    // بخش صنفی
    public Guid ClassSectionId { get; private set; }

    public DateTime EnrolledAtUtc { get; private set; }

    public DateTime? EndedAtUtc { get; private set; }

    public EnrollmentStatus Status { get; private set; }

    private StudentEnrollment()
    {
    }

    public StudentEnrollment(
        Guid studentSchoolRecordId,
        Guid academicYearId,
        Guid classSectionId)
    {
        if (studentSchoolRecordId == Guid.Empty)
            throw new ArgumentException("پرونده اداری شاگرد معتبر نیست.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException("سال تعلیمی معتبر نیست.");

        if (classSectionId == Guid.Empty)
            throw new ArgumentException("بخش صنف معتبر نیست.");

        Id = Guid.NewGuid();

        StudentSchoolRecordId = studentSchoolRecordId;
        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;

        EnrolledAtUtc = DateTime.UtcNow;
        Status = EnrollmentStatus.Active;
    }

    public void ChangeClassSection(Guid newClassSectionId)
{
    EnsureActive();

    if (newClassSectionId == Guid.Empty)
        throw new ArgumentException("صنف جدید معتبر نیست.");

    if (ClassSectionId == newClassSectionId)
        throw new InvalidOperationException(
            "شاگرد هم‌اکنون در همین بخش صنفی ثبت‌نام است.");

    ClassSectionId = newClassSectionId;
}

    public void Complete()
    {
        Close(EnrollmentStatus.Completed);
    }

    public void Transfer()
    {
        Close(EnrollmentStatus.Transferred);
    }

    public void Withdraw()
    {
        Close(EnrollmentStatus.Withdrawn);
    }

    public void Graduate()
    {
        Close(EnrollmentStatus.Graduated);
    }

    private void Close(EnrollmentStatus newStatus)
    {
        EnsureActive();

        Status = newStatus;
        EndedAtUtc = DateTime.UtcNow;
    }

    private void EnsureActive()
    {
        if (Status != EnrollmentStatus.Active)
        {
            throw new InvalidOperationException(
                "وضعیت این ثبت‌نام قبلاً تغییر کرده است.");
        }
    }
}