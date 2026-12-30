namespace HamrahSchool.Core.Entities;

public sealed class TimetablePeriod
{
    public Guid Id { get; private set; }
    public Guid TimetableShiftId { get; private set; }
    public int PeriodNumber { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsActive { get; private set; }

    private TimetablePeriod()
    {
    }

    public TimetablePeriod(
        Guid timetableShiftId,
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        if (timetableShiftId == Guid.Empty)
            throw new ArgumentException(
                "شناسه شیفت الزامی است.");

        Validate(periodNumber, startTime, endTime);

        Id = Guid.NewGuid();
        TimetableShiftId = timetableShiftId;
        PeriodNumber = periodNumber;
        StartTime = startTime;
        EndTime = endTime;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = null;
        IsActive = true;
    }

    internal TimetablePeriod WithSchedule(
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        Validate(periodNumber, startTime, endTime);

        return new TimetablePeriod(
            Id,
            TimetableShiftId,
            periodNumber,
            startTime,
            endTime,
            CreatedAtUtc,
            DateTime.UtcNow,
            IsActive);
    }

    internal TimetablePeriod WithActiveState(bool isActive)
    {
        return new TimetablePeriod(
            Id,
            TimetableShiftId,
            PeriodNumber,
            StartTime,
            EndTime,
            CreatedAtUtc,
            DateTime.UtcNow,
            isActive);
    }

    private TimetablePeriod(
        Guid id,
        Guid timetableShiftId,
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        bool isActive)
    {
        Validate(periodNumber, startTime, endTime);
        Id = id;
        TimetableShiftId = timetableShiftId;
        PeriodNumber = periodNumber;
        StartTime = startTime;
        EndTime = endTime;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        IsActive = isActive;
    }

    public bool Overlaps(TimeOnly startTime, TimeOnly endTime)
    {
        return StartTime < endTime &&
               startTime < EndTime;
    }

    private static void Validate(
        int periodNumber,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        if (periodNumber <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(periodNumber),
                "شماره دوره درسی باید عددی مثبت باشد.");

        if (endTime <= startTime)
            throw new ArgumentException(
                "زمان ختم دوره درسی باید بعد از زمان شروع باشد.");

        if (endTime - startTime != TimeSpan.FromMinutes(45))
            throw new ArgumentException(
                "مدت هر دوره درسی باید دقیقاً ۴۵ دقیقه باشد.");
    }
}
