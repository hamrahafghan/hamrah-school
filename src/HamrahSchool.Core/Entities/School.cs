using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public class School
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ClimateZone ClimateZone { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public bool IsActive { get; private set; }

    private School()
    {
    }

    // سازنده قبلی برای حفظ سازگاری با تست‌ها و کدهای موجود
    public School(string name)
        : this(name, ClimateZone.Cold)
    {
    }

    // سازنده جدید با تعیین منطقه تعلیمی
    public School(string name, ClimateZone climateZone)
    {
        SetName(name);
        SetClimateZone(climateZone);

        Id = Guid.NewGuid();
        CreatedAtUtc = DateTime.UtcNow;
        IsActive = true;
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "نام مکتب الزامی است.",
                nameof(name));

        if (name.Trim().Length > 200)
            throw new ArgumentException(
                "نام مکتب نمی‌تواند بیشتر از ۲۰۰ حرف باشد.");

        Name = name.Trim();
    }

    public void SetClimateZone(ClimateZone climateZone)
    {
        if (!Enum.IsDefined(climateZone))
            throw new ArgumentException(
                "منطقه تعلیمی نامعتبر است.",
                nameof(climateZone));

        ClimateZone = climateZone;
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