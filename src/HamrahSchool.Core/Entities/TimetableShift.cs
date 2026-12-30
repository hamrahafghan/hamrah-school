using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableShift
{
    private readonly List<TimetablePeriod> _periods = [];
    private readonly List<TimetableBreak> _breaks = [];

    public Guid Id { get; private set; }
    public Guid TimetableSettingsId { get; private set; }
    public Guid SchoolId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public TimeOnly? StartTime { get; private set; }
    public TimeOnly? EndTime { get; private set; }
    public int SortOrder { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<TimetablePeriod> Periods =>
        _periods.AsReadOnly();
    public IReadOnlyList<TimetableBreak> Breaks =>
        _breaks.AsReadOnly();

    private TimetableShift()
    {
    }

    public TimetableShift(
        Guid timetableSettingsId,
        Guid schoolId,
        string name,
        TimeOnly? startTime,
        TimeOnly? endTime,
        int sortOrder)
    {
        if (timetableSettingsId == Guid.Empty)
            throw new ArgumentException(
                "شناسه تنظیمات جدول اوقات الزامی است.");

        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب الزامی است.");

        ValidateName(name);
        ValidateTimeRange(startTime, endTime);

        if (sortOrder <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(sortOrder),
                "ترتیب شیفت باید عددی مثبت باشد.");

        Id = Guid.NewGuid();
        TimetableSettingsId = timetableSettingsId;
        SchoolId = schoolId;
        Name = name;
        NormalizedName = ShiftNameCanonicalizerV1.Normalize(name);
        StartTime = startTime;
        EndTime = endTime;
        SortOrder = sortOrder;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = null;
        IsActive = true;
    }

    internal void Update(
        string name,
        TimeOnly? startTime,
        TimeOnly? endTime,
        int sortOrder)
    {
        ValidateName(name);
        ValidateTimeRange(startTime, endTime);

        if (sortOrder <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(sortOrder),
                "ترتیب شیفت باید عددی مثبت باشد.");

        Name = name;
        NormalizedName = ShiftNameCanonicalizerV1.Normalize(name);
        StartTime = startTime;
        EndTime = endTime;
        SortOrder = sortOrder;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Activate()
    {
        ValidateSchedule();
        IsActive = true;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void AddPeriod(TimetablePeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);

        if (period.TimetableShiftId != Id)
            throw new ArgumentException(
                "دوره باید متعلق به همین شیفت باشد.");

        if (_periods.Any(existing =>
                existing.Id == period.Id ||
                existing.PeriodNumber == period.PeriodNumber))
        {
            throw new InvalidOperationException(
                "شناسه یا شماره دوره در شیفت تکراری است.");
        }

        if (period.IsActive &&
            _periods.Any(existing =>
                existing.IsActive &&
                existing.Overlaps(period.StartTime, period.EndTime)))
        {
            throw new InvalidOperationException(
                "دوره‌های فعال یک شیفت نباید هم‌پوشانی داشته باشند.");
        }

        _periods.Add(period);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void UpdatePeriod(
        Guid periodId,
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        var index = FindPeriodIndex(periodId);
        ReplacePeriod(_periods[index].WithSchedule(
            periodNumber,
            startTime,
            endTime));
    }

    public void ActivatePeriod(Guid periodId)
    {
        var index = FindPeriodIndex(periodId);
        ReplacePeriod(_periods[index].WithActiveState(true));
    }

    public void DeactivatePeriod(Guid periodId)
    {
        var index = FindPeriodIndex(periodId);
        ReplacePeriod(_periods[index].WithActiveState(false));
    }

    public void ReplacePeriod(TimetablePeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);

        var index = _periods.FindIndex(existing =>
            existing.Id == period.Id);
        if (index < 0 || period.TimetableShiftId != Id)
            throw new InvalidOperationException(
                "دوره متعلق به این شیفت نیست.");

        EnsurePeriodCanReplace(index, period);
        _periods[index] = period;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void AddBreak(TimetableBreak breakTime)
    {
        ArgumentNullException.ThrowIfNull(breakTime);

        if (breakTime.TimetableShiftId != Id)
            throw new ArgumentException(
                "وقفه باید متعلق به همین شیفت باشد.");

        if (_breaks.Any(existing => existing.Id == breakTime.Id))
            throw new InvalidOperationException(
                "شناسه وقفه در شیفت تکراری است.");

        if (breakTime.IsActive &&
            _periods.Any(period =>
                period.IsActive &&
                period.Overlaps(
                    breakTime.StartTime,
                    breakTime.EndTime)))
        {
            throw new InvalidOperationException(
                "وقفه فعال نباید با دوره فعال هم‌پوشانی داشته باشد.");
        }

        _breaks.Add(breakTime);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void UpdateBreak(
        Guid breakId,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int? afterPeriodNumber)
    {
        var index = FindBreakIndex(breakId);
        ReplaceBreak(_breaks[index].WithSchedule(
            name,
            startTime,
            endTime,
            afterPeriodNumber));
    }

    public void ActivateBreak(Guid breakId)
    {
        var index = FindBreakIndex(breakId);
        ReplaceBreak(_breaks[index].WithActiveState(true));
    }

    public void DeactivateBreak(Guid breakId)
    {
        var index = FindBreakIndex(breakId);
        ReplaceBreak(_breaks[index].WithActiveState(false));
    }

    public void ReplaceBreak(TimetableBreak breakTime)
    {
        ArgumentNullException.ThrowIfNull(breakTime);

        var index = _breaks.FindIndex(existing =>
            existing.Id == breakTime.Id);
        if (index < 0 || breakTime.TimetableShiftId != Id)
            throw new InvalidOperationException(
                "وقفه متعلق به این شیفت نیست.");

        if (breakTime.IsActive &&
            _periods.Any(period =>
                period.IsActive &&
                period.Overlaps(
                    breakTime.StartTime,
                    breakTime.EndTime)))
        {
            throw new InvalidOperationException(
                "وقفه فعال نباید با دوره فعال هم‌پوشانی داشته باشد.");
        }

        _breaks[index] = breakTime;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ValidateSchedule()
    {
        for (var leftIndex = 0; leftIndex < _periods.Count; leftIndex++)
        {
            var left = _periods[leftIndex];
            if (!left.IsActive)
                continue;

            for (var rightIndex = leftIndex + 1;
                 rightIndex < _periods.Count;
                 rightIndex++)
            {
                var right = _periods[rightIndex];
                if (right.IsActive &&
                    (left.PeriodNumber == right.PeriodNumber ||
                     left.Overlaps(right.StartTime, right.EndTime)))
                {
                    throw new InvalidOperationException(
                        "دوره‌های فعال یک شیفت باید شماره یکتا و زمان غیرهم‌پوشان داشته باشند.");
                }
            }
        }

        foreach (var breakTime in _breaks.Where(item => item.IsActive))
        {
            if (_periods.Any(period =>
                    period.IsActive &&
                    period.Overlaps(
                        breakTime.StartTime,
                        breakTime.EndTime)))
            {
                throw new InvalidOperationException(
                    "وقفه فعال نباید با دوره فعال هم‌پوشانی داشته باشد.");
            }
        }
    }

    private void EnsurePeriodCanReplace(
        int replaceIndex,
        TimetablePeriod replacement)
    {
        for (var index = 0; index < _periods.Count; index++)
        {
            if (index == replaceIndex)
                continue;

            var existing = _periods[index];
            if (existing.PeriodNumber == replacement.PeriodNumber ||
                (existing.IsActive &&
                 replacement.IsActive &&
                 existing.Overlaps(
                     replacement.StartTime,
                     replacement.EndTime)))
            {
                throw new InvalidOperationException(
                    "دوره جایگزین شماره تکراری یا هم‌پوشانی دارد.");
            }
        }

        if (replacement.IsActive &&
            _breaks.Any(breakTime =>
                breakTime.IsActive &&
                breakTime.Overlaps(
                    replacement.StartTime,
                    replacement.EndTime)))
        {
            throw new InvalidOperationException(
                "دوره جایگزین با وقفه فعال هم‌پوشانی دارد.");
        }
    }

    private int FindPeriodIndex(Guid periodId)
    {
        if (periodId == Guid.Empty)
            throw new ArgumentException("شناسه دوره الزامی است.");

        var index = _periods.FindIndex(period => period.Id == periodId);
        if (index < 0)
            throw new InvalidOperationException(
                "دوره متعلق به این شیفت نیست.");

        return index;
    }

    private int FindBreakIndex(Guid breakId)
    {
        if (breakId == Guid.Empty)
            throw new ArgumentException("شناسه وقفه الزامی است.");

        var index = _breaks.FindIndex(breakTime => breakTime.Id == breakId);
        if (index < 0)
            throw new InvalidOperationException(
                "وقفه متعلق به این شیفت نیست.");

        return index;
    }

    private static void ValidateName(string? name)
    {
        if (name is null)
            throw new ArgumentNullException(nameof(name));

        _ = ShiftNameCanonicalizerV1.Normalize(name);

        if (name.Length > 100)
            throw new ArgumentException(
                "نام شیفت نمی‌تواند بیشتر از ۱۰۰ حرف باشد.");
    }

    private static void ValidateTimeRange(
        TimeOnly? startTime,
        TimeOnly? endTime)
    {
        if (startTime.HasValue != endTime.HasValue)
            throw new ArgumentException(
                "زمان شروع و ختم شیفت باید با هم تعیین شوند.");

        if (startTime.HasValue &&
            endTime.HasValue &&
            endTime.Value <= startTime.Value)
        {
            throw new ArgumentException(
                "زمان ختم شیفت باید بعد از زمان شروع باشد.");
        }
    }
}
