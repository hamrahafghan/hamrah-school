namespace HamrahSchool.Core.Entities;

public class Subject
{
    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    private Subject()
    {
    }

    public Subject(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("کد مضمون الزامی است.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام مضمون الزامی است.");

        if (name.Trim().Length > 150)
            throw new ArgumentException("نام مضمون بیش از حد طولانی است.");

        Code = code.Trim();
        Name = name.Trim();
        Id = Guid.NewGuid();
        IsActive = true;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام مضمون الزامی است.");

        if (name.Trim().Length > 150)
            throw new ArgumentException("نام مضمون بیش از حد طولانی است.");

        Name = name.Trim();
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
