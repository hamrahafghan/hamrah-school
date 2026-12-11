namespace HamrahSchool.Core.Entities;

public class School
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public bool IsActive { get; private set; }

    private School()
    {
    }

    public School(string name)
    {
        SetName(name);

        Id = Guid.NewGuid();
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام مکتب الزامی است.", nameof(name));

        if (name.Trim().Length > 200)
            throw new ArgumentException("نام مکتب نمی‌تواند بیشتر از ۲۰۰ حرف باشد.");

        Name = name.Trim();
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
