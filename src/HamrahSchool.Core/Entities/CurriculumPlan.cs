namespace HamrahSchool.Core.Entities;

public class CurriculumPlan
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string EffectiveFromAcademicYear { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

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
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
