namespace HamrahSchool.Core.Entities;

public class AcademicYear
{
    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private AcademicYear() { }

    public AcademicYear(Guid schoolId, string name)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException("انتخاب مکتب الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("سال تعلیمی الزامی است.");
        if (name.Trim().Length > 50)
            throw new ArgumentException("نام سال تعلیمی بیش از حد طولانی است.");

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        Name = name.Trim();
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
