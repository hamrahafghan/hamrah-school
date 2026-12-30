namespace HamrahSchool.Core.ValueObjects;

/// <summary>
/// Immutable audit record describing a snapshot captured for a timetable version.
/// A snapshot history entry is never modified or deleted.
/// </summary>
public sealed class TimetableSnapshotHistoryEntry
{
    public Guid TimetableVersionId { get; }
    public Guid SnapshotId { get; }
    public int SequenceNumber { get; }
    public DateTime CapturedAtUtc { get; }
    public Guid ActorId { get; }
    public Guid? PreviousSnapshotId { get; }
    public string Reason { get; }

    public bool IsReplacement => PreviousSnapshotId.HasValue;

    public TimetableSnapshotHistoryEntry(
        Guid timetableVersionId,
        Guid snapshotId,
        int sequenceNumber,
        DateTime capturedAtUtc,
        Guid actorId,
        string reason,
        Guid? previousSnapshotId = null)
    {
        if (timetableVersionId == Guid.Empty)
            throw new ArgumentException(
                "شناسه نسخه تقسیم اوقات الزامی است.",
                nameof(timetableVersionId));

        if (snapshotId == Guid.Empty)
            throw new ArgumentException(
                "شناسه Snapshot الزامی است.",
                nameof(snapshotId));

        if (sequenceNumber < 1)
            throw new ArgumentOutOfRangeException(
                nameof(sequenceNumber));

        if (actorId == Guid.Empty)
            throw new ArgumentException(
                "شناسه کاربر ثبت‌کننده الزامی است.",
                nameof(actorId));

        if (previousSnapshotId == Guid.Empty)
            throw new ArgumentException(
                "شناسه Snapshot قبلی معتبر نیست.",
                nameof(previousSnapshotId));

        if (previousSnapshotId == snapshotId)
            throw new ArgumentException(
                "Snapshot جایگزین باید شناسه متفاوت داشته باشد.",
                nameof(previousSnapshotId));

        if (capturedAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException(
                "زمان ثبت باید UTC باشد.",
                nameof(capturedAtUtc));

        var normalizedReason = reason?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedReason))
            throw new ArgumentException(
                "دلیل ثبت Snapshot الزامی است.",
                nameof(reason));

        TimetableVersionId = timetableVersionId;
        SnapshotId = snapshotId;
        SequenceNumber = sequenceNumber;
        CapturedAtUtc = capturedAtUtc;
        ActorId = actorId;
        PreviousSnapshotId = previousSnapshotId;
        Reason = normalizedReason;
    }
}
