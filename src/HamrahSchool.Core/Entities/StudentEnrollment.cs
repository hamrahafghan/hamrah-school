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

    public Guid StudentId { get; private set; }

    public Guid ClassSectionId { get; private set; }

    public DateTime EnrolledAtUtc { get; private set; }

    public DateTime? EndedAtUtc { get; private set; }

    public EnrollmentStatus Status { get; private set; }

    private StudentEnrollment()
    {
    }

    public StudentEnrollment(Guid studentId, Guid classSectionId)
    {
        if (studentId == Guid.Empty)
            throw new ArgumentException("شاگرد معتبر نیست.");

        if (classSectionId == Guid.Empty)
            throw new ArgumentException("بخش صنف معتبر نیست.");

        Id = Guid.NewGuid();
        StudentId = studentId;
        ClassSectionId = classSectionId;
        EnrolledAtUtc = DateTime.UtcNow;
        Status = EnrollmentStatus.Active;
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