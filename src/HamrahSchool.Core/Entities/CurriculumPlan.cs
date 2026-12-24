namespace HamrahSchool.Core.Entities;

public class CurriculumPlan
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string EffectiveFromAcademicYear { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public bool IsApproved { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private CurriculumPlan()
    {
    }

    public CurriculumPlan(string name, string effectiveFromAcademicYear)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نصاب درسی الزامی است.");

        if (string.IsNullOrWhiteSpace(effectiveFromAcademicYear))
            throw new ArgumentException("سال تعلیمی الزامی است.");

        Name = name.Trim();
        EffectiveFromAcademicYear = effectiveFromAcademicYear.Trim();
        Id = Guid.NewGuid();
        CreatedAtUtc = DateTime.UtcNow;

        // ایجاد یک نصاب به‌تنهایی تأیید رسمی آن محسوب نمی‌شود.
        IsActive = true;
    }

    public void MakeDraft()
    {
        IsActive = false;
        IsApproved = false;
    }

    public void ApproveAndActivate()
    {
        IsApproved = true;
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        if (!IsApproved)
            throw new InvalidOperationException(
                "نصاب درسی پیش از تأیید قابل فعال‌سازی نیست.");

        IsActive = true;
    }

    public void EnsureEditable()
    {
        if (IsApproved)
            throw new InvalidOperationException(
                "نصاب تأییدشده قفل است و قابل ویرایش نیست.");
    }
}
