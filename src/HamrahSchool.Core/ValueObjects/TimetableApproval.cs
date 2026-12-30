using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.ValueObjects;

public sealed class TimetableApproval
{
    public Guid SnapshotId { get; }
    public string SourceFingerprint { get; }
    public Guid EducationSupervisorId { get; }
    public DateTime ApprovedAtUtc { get; }
    public string? Reason { get; }

    public TimetableApproval(
        Guid snapshotId,
        string sourceFingerprint,
        Guid educationSupervisorId,
        DateTime approvedAtUtc,
        string? reason)
    {
        if (snapshotId == Guid.Empty)
            throw new ArgumentException("شناسه Snapshot تأییدشده الزامی است.");
        if (!TimetableSourceFingerprint.IsValid(sourceFingerprint))
            throw new ArgumentException(
                "SourceFingerprint تأیید باید SHA-256 نسخه‌دار معتبر باشد.");
        if (educationSupervisorId == Guid.Empty)
            throw new ArgumentException("شناسه EducationSupervisor الزامی است.");
        if (approvedAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("زمان تأیید باید UTC باشد.");

        SnapshotId = snapshotId;
        SourceFingerprint = sourceFingerprint;
        EducationSupervisorId = educationSupervisorId;
        ApprovedAtUtc = approvedAtUtc;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}

public sealed class TimetableSourceDriftAuditEvent
{
    public const string EventTypeName = "TimetableSourceDriftReturnedToDraft";

    public Guid VersionId { get; }
    public TimetableVersionStatus PriorStatus { get; }
    public Guid PriorSnapshotId { get; }
    public string PriorSourceFingerprint { get; }
    public string CurrentSourceFingerprint { get; }
    public string Reason { get; }
    public Guid ActorId { get; }
    public DateTime OccurredAtUtc { get; }
    public TimetableApproval? InvalidatedApproval { get; }
    public string EventType => EventTypeName;

    public TimetableSourceDriftAuditEvent(
        Guid versionId,
        TimetableVersionStatus priorStatus,
        Guid priorSnapshotId,
        string priorSourceFingerprint,
        string currentSourceFingerprint,
        string reason,
        Guid actorId,
        DateTime occurredAtUtc,
        TimetableApproval? invalidatedApproval)
    {
        if (versionId == Guid.Empty ||
            priorSnapshotId == Guid.Empty ||
            actorId == Guid.Empty)
        {
            throw new ArgumentException("شناسه‌های رویداد Source Drift الزامی است.");
        }
        if (priorStatus is not (
                TimetableVersionStatus.Submitted or
                TimetableVersionStatus.Approved))
        {
            throw new ArgumentException(
                "رویداد Source Drift فقط برای نسخه Submitted یا Approved است.");
        }
        if (!TimetableSourceFingerprint.IsValid(priorSourceFingerprint) ||
            !TimetableSourceFingerprint.IsValid(currentSourceFingerprint))
        {
            throw new ArgumentException(
                "Fingerprint قبلی و جدید باید SHA-256 نسخه‌دار معتبر باشند.");
        }
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("علت Source Drift الزامی است.");
        if (occurredAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("زمان رویداد باید UTC باشد.");
        if (priorStatus == TimetableVersionStatus.Approved &&
            invalidatedApproval is null)
        {
            throw new ArgumentException(
                "رویداد ابطال تأیید باید جزئیات تأیید قبلی را حفظ کند.");
        }
        if (priorStatus == TimetableVersionStatus.Approved &&
            (invalidatedApproval!.SnapshotId != priorSnapshotId ||
             !StringComparer.Ordinal.Equals(
                 invalidatedApproval.SourceFingerprint,
                 priorSourceFingerprint)))
        {
            throw new ArgumentException(
                "تأیید ابطال‌شده باید به Snapshot و Fingerprint قبلی متصل باشد.");
        }
        if (priorStatus == TimetableVersionStatus.Submitted &&
            invalidatedApproval is not null)
        {
            throw new ArgumentException(
                "نسخه Submitted نباید تأیید قبلی داشته باشد.");
        }

        VersionId = versionId;
        PriorStatus = priorStatus;
        PriorSnapshotId = priorSnapshotId;
        PriorSourceFingerprint = priorSourceFingerprint;
        CurrentSourceFingerprint = currentSourceFingerprint;
        Reason = reason.Trim();
        ActorId = actorId;
        OccurredAtUtc = occurredAtUtc;
        InvalidatedApproval = invalidatedApproval;
    }
}
