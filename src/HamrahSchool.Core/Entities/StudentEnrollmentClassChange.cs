namespace HamrahSchool.Core.Entities;

public sealed class StudentEnrollmentClassChange
{
    public Guid Id { get; private set; }

    public Guid StudentEnrollmentId { get; private set; }

    public Guid AcademicYearId { get; private set; }

    public Guid PreviousClassSectionId { get; private set; }

    public Guid NewClassSectionId { get; private set; }

    public DateTime ChangedAtUtc { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    private StudentEnrollmentClassChange()
    {
    }

    public StudentEnrollmentClassChange(
        Guid studentEnrollmentId,
        Guid academicYearId,
        Guid previousClassSectionId,
        Guid newClassSectionId,
        string reason)
    {
        if (studentEnrollmentId == Guid.Empty)
            throw new ArgumentException("ثبت‌نام شاگرد معتبر نیست.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException("سال تعلیمی معتبر نیست.");

        if (previousClassSectionId == Guid.Empty)
            throw new ArgumentException("صنف قبلی معتبر نیست.");

        if (newClassSectionId == Guid.Empty)
            throw new ArgumentException("صنف جدید معتبر نیست.");

        if (previousClassSectionId == newClassSectionId)
            throw new ArgumentException("صنف جدید با صنف قبلی یکسان است.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("دلیل تغییر صنف الزامی است.");

        if (reason.Trim().Length > 500)
            throw new ArgumentException("دلیل تغییر صنف نمی‌تواند بیشتر از ۵۰۰ حرف باشد.");

        Id = Guid.NewGuid();
        StudentEnrollmentId = studentEnrollmentId;
        AcademicYearId = academicYearId;
        PreviousClassSectionId = previousClassSectionId;
        NewClassSectionId = newClassSectionId;
        ChangedAtUtc = DateTime.UtcNow;
        Reason = reason.Trim();
    }
}
