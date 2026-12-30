using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableSettings
{
    private readonly List<TimetableShift> _shifts = [];

    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public int SchoolDayCount { get; private set; }
    public int PeriodDurationMinutes { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<TimetableShift> Shifts =>
        _shifts.AsReadOnly();

    private TimetableSettings()
    {
    }

    public TimetableSettings(Guid schoolId)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مکتب الزامی است.",
                nameof(schoolId));

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        SchoolDayCount = 6;
        PeriodDurationMinutes = 45;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = null;
        IsActive = true;
    }

    public void ChangeSchoolDayCount(int schoolDayCount)
    {
        if (schoolDayCount != 6)
            throw new ArgumentOutOfRangeException(
                nameof(schoolDayCount),
                "جدول هفتگی فعلاً باید دقیقاً شش روز مکتب داشته باشد.");

        SchoolDayCount = schoolDayCount;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ChangePeriodDurationMinutes(int periodDurationMinutes)
    {
        if (periodDurationMinutes != 45)
            throw new ArgumentOutOfRangeException(
                nameof(periodDurationMinutes),
                "مدت هر دوره درسی فعلاً باید دقیقاً ۴۵ دقیقه باشد.");

        PeriodDurationMinutes = periodDurationMinutes;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void UpdateConfiguration(
        int schoolDayCount,
        int periodDurationMinutes)
    {
        if (schoolDayCount != 6)
            throw new ArgumentOutOfRangeException(
                nameof(schoolDayCount),
                "جدول هفتگی فعلاً باید دقیقاً شش روز مکتب داشته باشد.");

        if (periodDurationMinutes != 45)
            throw new ArgumentOutOfRangeException(
                nameof(periodDurationMinutes),
                "مدت هر دوره درسی فعلاً باید دقیقاً ۴۵ دقیقه باشد.");

        SchoolDayCount = schoolDayCount;
        PeriodDurationMinutes = periodDurationMinutes;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void AddShift(
        TimetableShift shift,
        IEnumerable<TimetableShift>? shiftsInSchool = null)
    {
        ArgumentNullException.ThrowIfNull(shift);
        EnsureOwnedShift(shift);
        shift.ValidateSchedule();
        EnsureUniqueNormalizedName(shift, shiftsInSchool);

        if (_shifts.Any(existing =>
                existing.Id == shift.Id ||
                existing.NormalizedName == shift.NormalizedName))
        {
            throw new InvalidOperationException(
                "شناسه یا نام نرمال‌شده شیفت در تنظیمات تکراری است.");
        }

        _shifts.Add(shift);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ReplaceShift(
        TimetableShift shift,
        IEnumerable<TimetableShift>? shiftsInSchool = null)
    {
        ArgumentNullException.ThrowIfNull(shift);
        EnsureOwnedShift(shift);

        var index = _shifts.FindIndex(existing => existing.Id == shift.Id);

        if (index < 0)
            throw new InvalidOperationException(
                "شیفت متعلق به این تنظیمات نیست.");

        shift.ValidateSchedule();
        EnsureUniqueNormalizedName(shift, shiftsInSchool);

        _shifts[index] = shift;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void UpdateShift(
        Guid shiftId,
        string name,
        TimeOnly? startTime,
        TimeOnly? endTime,
        int sortOrder,
        IEnumerable<TimetableShift> shiftsInSchool)
    {
        if (shiftId == Guid.Empty)
            throw new ArgumentException("شناسه شیفت الزامی است.");
        ArgumentNullException.ThrowIfNull(shiftsInSchool);

        var shift = _shifts.FirstOrDefault(item => item.Id == shiftId)
            ?? throw new InvalidOperationException(
                "شیفت متعلق به این تنظیمات نیست.");
        var normalizedName = ShiftNameCanonicalizerV1.Normalize(name);

        if (_shifts.Concat(shiftsInSchool).Any(item =>
                item is not null &&
                item.SchoolId == SchoolId &&
                item.Id != shiftId &&
                item.NormalizedName == normalizedName))
        {
            throw new InvalidOperationException(
                "نام نرمال‌شده شیفت در محدوده مکتب تکراری است.");
        }

        shift.Update(name, startTime, endTime, sortOrder);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void RemoveOrDeactivateShift(Guid shiftId)
    {
        if (shiftId == Guid.Empty)
            throw new ArgumentException("شناسه شیفت الزامی است.");

        var shift = _shifts.FirstOrDefault(item => item.Id == shiftId)
            ?? throw new InvalidOperationException(
                "شیفت متعلق به این تنظیمات نیست.");

        shift.Deactivate();
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public static void EnsureSchoolWideShiftNamesAreUnique(
        IEnumerable<TimetableShift> schoolShifts)
    {
        ArgumentNullException.ThrowIfNull(schoolShifts);
        var shifts = schoolShifts.ToArray();

        if (shifts.Any(shift => shift is null))
            throw new ArgumentException(
                "مجموعه شیفت‌ها نمی‌تواند مقدار خالی داشته باشد.");

        if (shifts
            .GroupBy(shift => (shift.SchoolId, shift.NormalizedName))
            .Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException(
                "نام نرمال‌شده شیفت باید در محدوده مکتب یکتا باشد.");
        }
    }

    private void EnsureOwnedShift(TimetableShift shift)
    {
        if (shift.TimetableSettingsId != Id ||
            shift.SchoolId != SchoolId)
        {
            throw new ArgumentException(
                "شیفت باید متعلق به همین تنظیمات و مکتب باشد.");
        }
    }

    private void EnsureUniqueNormalizedName(
        TimetableShift shift,
        IEnumerable<TimetableShift>? shiftsInSchool)
    {
        if (_shifts.Any(existing =>
                existing.Id != shift.Id &&
                existing.NormalizedName == shift.NormalizedName))
        {
            throw new InvalidOperationException(
                "نام نرمال‌شده شیفت در تنظیمات تکراری است.");
        }

        if (shiftsInSchool is not null &&
            shiftsInSchool.Any(existing =>
                existing is not null &&
                existing.SchoolId == SchoolId &&
                existing.Id != shift.Id &&
                existing.NormalizedName == shift.NormalizedName))
        {
            throw new InvalidOperationException(
                "نام نرمال‌شده شیفت در محدوده مکتب تکراری است.");
        }
    }
}
