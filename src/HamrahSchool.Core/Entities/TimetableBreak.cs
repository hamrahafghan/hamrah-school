namespace HamrahSchool.Core.Entities;

public sealed class TimetableBreak
{
    public Guid Id { get; private set; }
    public Guid TimetableShiftId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int? AfterPeriodNumber { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private TimetableBreak()
    {
    }

    public TimetableBreak(
        Guid timetableShiftId,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int? afterPeriodNumber)
    {
        if (timetableShiftId == Guid.Empty)
            throw new ArgumentException(
                "شناسه شیفت الزامی است.");

        ValidateName(name);
        ValidateTimeRange(startTime, endTime);

        if (afterPeriodNumber.HasValue &&
            afterPeriodNumber.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(afterPeriodNumber),
                "شماره دوره قبل از وقفہ باید عددی مثبت باشد.");
        }

        Id = Guid.NewGuid();
        TimetableShiftId = timetableShiftId;
        Name = name.Trim();
        StartTime = startTime;
        EndTime = endTime;
        AfterPeriodNumber = afterPeriodNumber;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = null;
        IsActive = true;
    }

    internal TimetableBreak WithSchedule(
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int? afterPeriodNumber)
    {
        ValidateName(name);
        ValidateTimeRange(startTime, endTime);

        if (afterPeriodNumber.HasValue &&
            afterPeriodNumber.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(afterPeriodNumber),
                "شماره دوره قبل از وقفہ باید عددی مثبت باشد.");
        }

        return new TimetableBreak(
            Id,
            TimetableShiftId,
            name.Trim(),
            startTime,
            endTime,
            afterPeriodNumber,
            CreatedAtUtc,
            DateTime.UtcNow,
            IsActive);
    }

    internal TimetableBreak WithActiveState(bool isActive)
    {
        return new TimetableBreak(
            Id,
            TimetableShiftId,
            Name,
            StartTime,
            EndTime,
            AfterPeriodNumber,
            CreatedAtUtc,
            DateTime.UtcNow,
            isActive);
    }

    private TimetableBreak(
        Guid id,
        Guid timetableShiftId,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int? afterPeriodNumber,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        bool isActive)
    {
        Id = id;
        TimetableShiftId = timetableShiftId;
        Name = name;
        StartTime = startTime;
        EndTime = endTime;
        AfterPeriodNumber = afterPeriodNumber;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        IsActive = isActive;
    }

    public bool Overlaps(TimeOnly startTime, TimeOnly endTime)
    {
        return StartTime < endTime &&
               startTime < EndTime;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام وقفہ الزامی است.");

        if (name.Trim().Length > 100)
            throw new ArgumentException(
                "نام وقفہ نمی‌تواند بیشتر از ۱۰۰ حرف باشد.");
    }

    private static void ValidateTimeRange(
        TimeOnly startTime,
        TimeOnly endTime)
    {
        if (endTime <= startTime)
            throw new ArgumentException(
                "زمان ختم وقفہ باید بعد از زمان شروع باشد.");
    }
}
