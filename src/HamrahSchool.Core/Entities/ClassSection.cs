namespace HamrahSchool.Core.Entities;

public class ClassSection
{
    public Guid Id { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid? CurriculumPlanId { get; private set; }
    public Guid GradeId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private ClassSection() { }

    public ClassSection(Guid academicYearId, Guid gradeId, string name)
    {
        if (academicYearId == Guid.Empty)
            throw new ArgumentException("سال تعلیمی معتبر نیست.");
        if (gradeId == Guid.Empty)
            throw new ArgumentException("صنف معتبر نیست.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام بخش الزامی است.");
        if (name.Trim().Length > 50)
            throw new ArgumentException("نام بخش بیش از حد طولانی است.");

        Id = Guid.NewGuid();
        AcademicYearId = academicYearId;
        GradeId = gradeId;
        Name = name.Trim();
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام بخش الزامی است.");

        if (name.Trim().Length > 50)
            throw new ArgumentException("نام بخش بیش از حد طولانی است.");

        Name = name.Trim();
    }

    public void AssignCurriculumPlan(
        CurriculumPlan curriculumPlan,
        AcademicYear academicYear)
    {
        ArgumentNullException.ThrowIfNull(curriculumPlan);
        ArgumentNullException.ThrowIfNull(academicYear);

        if (AcademicYearId != academicYear.Id ||
            curriculumPlan.AcademicYearId != academicYear.Id ||
            curriculumPlan.SchoolId != academicYear.SchoolId)
        {
            throw new ArgumentException(
                "نصاب درسی باید به همین مکتب و سال تعلیمی تعلق داشته باشد.",
                nameof(curriculumPlan));
        }

        if (CurriculumPlanId is Guid assignedPlanId &&
            assignedPlanId != curriculumPlan.Id)
        {
            throw new InvalidOperationException(
                "نصاب درسی این بخش صنفی قبلاً تعیین شده است.");
        }

        CurriculumPlanId = curriculumPlan.Id;
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
