using HamrahSchool.Core.Enums;
using HamrahSchool.Core.Services;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableVersion
{
    private readonly List<TimetableEntry> _entries = [];
    private readonly List<TimetableApproval> _approvalHistory = [];
    private readonly List<TimetableSourceDriftAuditEvent> _sourceDriftEvents = [];
    private readonly List<TimetableSnapshotHistoryEntry> _snapshotHistory = [];

    public Guid Id { get; private set; }
    public Guid TimetableSettingsId { get; private set; }
    public Guid SchoolId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public int VersionNumber { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public TimetableVersionStatus Status { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public Guid? SubmittedByUserId { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public Guid? RejectedByUserId { get; private set; }
    public Guid? PublishedByUserId { get; private set; }
    public Guid? ArchivedByUserId { get; private set; }
    public string? ApprovalReason { get; private set; }
    public string? RejectionReason { get; private set; }
    public TimetableSnapshot? Snapshot { get; private set; }
    public TimetableApproval? CurrentApproval { get; private set; }
    public IReadOnlyList<TimetableEntry> Entries => _entries.AsReadOnly();
    public IReadOnlyList<TimetableApproval> ApprovalHistory =>
        _approvalHistory.AsReadOnly();
    public IReadOnlyList<TimetableSourceDriftAuditEvent> SourceDriftEvents =>
        _sourceDriftEvents.AsReadOnly();
    public IReadOnlyList<TimetableSnapshotHistoryEntry> SnapshotHistory =>
        _snapshotHistory.AsReadOnly();
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public DateTime? ArchivedAtUtc { get; private set; }
    public Guid? LastGenerationRunId { get; private set; }

    private TimetableVersion()
    {
    }

    public TimetableVersion(
        Guid timetableSettingsId,
        Guid schoolId,
        Guid academicYearId,
        int versionNumber,
        string name,
        Guid? createdByUserId = null,
        Guid? id = null)
    {
        if (timetableSettingsId == Guid.Empty)
            throw new ArgumentException("شناسه تنظیمات جدول اوقات الزامی است.");
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب الزامی است.");
        if (academicYearId == Guid.Empty)
            throw new ArgumentException("شناسه سال تعلیمی الزامی است.");
        if (versionNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionNumber));
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("شناسه سازنده معتبر نیست.");
        if (id == Guid.Empty)
            throw new ArgumentException("شناسه نسخه معتبر نیست.", nameof(id));

        ValidateName(name);

        Id = id ?? Guid.NewGuid();
        TimetableSettingsId = timetableSettingsId;
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        VersionNumber = versionNumber;
        Name = name.Trim();
        CreatedByUserId = createdByUserId;
        Status = TimetableVersionStatus.Draft;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void Rename(string name)
    {
        EnsureDraft();
        ValidateName(name);
        Name = name.Trim();
    }

    public Guid AddEditableEntry(
        TimetableEntryDraft draft,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureEntriesEditable();
        ArgumentNullException.ThrowIfNull(draft);

        var entry = CreateEntry(draft);
        EnsureNoLocalConflict(entry, null);
        _entries.Add(entry);
        return entry.Id;
    }

    public void ReplaceEditableEntry(
        Guid entryId,
        TimetableEntryDraft draft,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureEntriesEditable();
        if (entryId == Guid.Empty)
            throw new ArgumentException("شناسه ردیف الزامی است.");
        ArgumentNullException.ThrowIfNull(draft);

        var index = _entries.FindIndex(entry => entry.Id == entryId);
        if (index < 0)
            throw new InvalidOperationException(
                "ردیف موردنظر متعلق به این نسخه نیست.");

        var replacement = CreateEntry(draft);
        EnsureNoLocalConflict(replacement, entryId);
        _entries[index] = replacement;
    }

    public void RemoveEditableEntry(
        Guid entryId,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureEntriesEditable();
        if (entryId == Guid.Empty)
            throw new ArgumentException("شناسه ردیف الزامی است.");

        var index = _entries.FindIndex(entry => entry.Id == entryId);
        if (index < 0)
            throw new InvalidOperationException(
                "ردیف موردنظر متعلق به این نسخه نیست.");

        _entries.RemoveAt(index);
    }

    public void SelectGeneratedProposal(
        Guid schoolPrincipalId,
        TimetableSnapshot sourceSnapshot,
        TimetableProposal proposal,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureDraft();
        EnsureActor(schoolPrincipalId, nameof(schoolPrincipalId));
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(proposal);

        EnsureSnapshotContext(sourceSnapshot);
        EnsureSnapshotValid(sourceSnapshot);

        if (!StringComparer.Ordinal.Equals(
                proposal.SourceFingerprint,
                sourceSnapshot.SourceFingerprint))
        {
            throw new InvalidOperationException(
                "پیشنهاد بر مبنای Fingerprint این Snapshot تولید نشده است.");
        }

        var proposedEntries = proposal.Entries
            .Select(CreateEntry)
            .ToArray();
        var result = new TimetableSolutionValidator().ValidateEntries(
            sourceSnapshot,
            proposedEntries,
            Id);
        EnsureValid(result);

        _entries.Clear();
        _entries.AddRange(proposedEntries);
        RegisterSnapshot(sourceSnapshot, schoolPrincipalId,
            "ثبت Snapshot منابع برای پیشنهاد تولیدشده.");
        Snapshot = sourceSnapshot;
        CurrentApproval = null;
        Status = TimetableVersionStatus.Generated;
    }

    public void ReplaceSourceSnapshotAfterRevalidation(
        TimetableSnapshot currentSnapshot,
        AcademicYearStatus academicYearStatus,
        Guid actorId,
        string reason)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureEntriesEditable();
        ArgumentNullException.ThrowIfNull(currentSnapshot);
        EnsureActor(actorId, nameof(actorId));
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("دلیل جایگزینی Snapshot الزامی است.", nameof(reason));

        EnsureSnapshotContext(currentSnapshot);
        EnsureSnapshotValid(currentSnapshot);

        if (_entries.Count > 0)
        {
            var result = new TimetableSolutionValidator().ValidateEntries(
                currentSnapshot,
                _entries,
                Id);
            EnsureValid(result);
        }

        var previousSnapshot = RequireSnapshot();
        if (previousSnapshot.SnapshotId == currentSnapshot.SnapshotId)
            throw new InvalidOperationException(
                "Snapshot جایگزین باید شناسه جدید داشته باشد.");

        RegisterSnapshot(
            currentSnapshot,
            actorId,
            reason,
            previousSnapshot.SnapshotId);

        Snapshot = currentSnapshot;
        CurrentApproval = null;
    }

    public void SubmitForReview(
        Guid schoolPrincipalId,
        string currentSourceFingerprint,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Generated);
        EnsureActor(schoolPrincipalId, nameof(schoolPrincipalId));

        var snapshot = RequireSnapshot();
        EnsureCurrentFingerprint(snapshot, currentSourceFingerprint);
        EnsureSnapshotValid(snapshot);
        EnsureValid(new TimetableSolutionValidator().ValidateEntries(
            snapshot,
            _entries,
            Id));

        Status = TimetableVersionStatus.Submitted;
        SubmittedByUserId = schoolPrincipalId;
        SubmittedAtUtc = DateTime.UtcNow;
        ReviewedByUserId = null;
        ReviewedAtUtc = null;
        RejectedByUserId = null;
        RejectionReason = null;
        ApprovalReason = null;
        CurrentApproval = null;
    }

    public void Approve(
        Guid educationSupervisorId,
        string? reason,
        string currentSourceFingerprint,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Submitted);
        EnsureActor(educationSupervisorId, nameof(educationSupervisorId));

        var snapshot = RequireSnapshot();
        if (!FingerprintMatches(snapshot, currentSourceFingerprint))
        {
            ReturnStaleVersionToDraft(
                "منابع پس از ارسال تغییر کرده‌اند.",
                currentSourceFingerprint,
                educationSupervisorId);
            throw new InvalidOperationException(
                "منابع تغییر کرده‌اند؛ بررسی متوقف و نسخه به Draft بازگشت.");
        }

        EnsureSnapshotValid(snapshot);
        EnsureValid(new TimetableSolutionValidator().ValidateEntries(
            snapshot,
            _entries,
            Id));

        var approval = new TimetableApproval(
            snapshot.SnapshotId,
            snapshot.SourceFingerprint,
            educationSupervisorId,
            DateTime.UtcNow,
            reason);

        CurrentApproval = approval;
        _approvalHistory.Add(approval);
        Status = TimetableVersionStatus.Approved;
        ReviewedByUserId = educationSupervisorId;
        ReviewedAtUtc = approval.ApprovedAtUtc;
        ApprovalReason = approval.Reason;
        RejectionReason = null;
    }

    public void Reject(
        Guid educationSupervisorId,
        string reason,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Submitted);
        EnsureActor(educationSupervisorId, nameof(educationSupervisorId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("دلیل رد جدول اوقات الزامی است.");

        Status = TimetableVersionStatus.Rejected;
        RejectedByUserId = educationSupervisorId;
        ReviewedByUserId = educationSupervisorId;
        ReviewedAtUtc = DateTime.UtcNow;
        RejectionReason = reason.Trim();
        ApprovalReason = null;
        CurrentApproval = null;
    }

    public void ReturnRejectedVersionToDraft(
        Guid schoolPrincipalId,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Rejected);
        EnsureActor(schoolPrincipalId, nameof(schoolPrincipalId));

        Status = TimetableVersionStatus.Draft;
        SubmittedByUserId = null;
        SubmittedAtUtc = null;
        CurrentApproval = null;
    }

    public void ReturnStaleVersionToDraft(
        string reason,
        string currentSourceFingerprint,
        Guid actorId)
    {
        if (Status is not (
                TimetableVersionStatus.Submitted or
                TimetableVersionStatus.Approved))
        {
            throw new InvalidOperationException(
                "فقط نسخه Submitted یا Approved stale قابل بازگشت است.");
        }
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("علت بازگشت به Draft الزامی است.");
        EnsureActor(actorId, nameof(actorId));

        var snapshot = RequireSnapshot();
        if (!TimetableSourceFingerprint.IsValid(currentSourceFingerprint))
            throw new ArgumentException(
                "Fingerprint فعلی باید SHA-256 نسخه‌دار معتبر باشد.");
        if (FingerprintMatches(snapshot, currentSourceFingerprint))
            throw new InvalidOperationException(
                "Fingerprint منابع تغییر نکرده است.");

        var priorStatus = Status;
        var priorApproval = CurrentApproval;
        var sourceDrift = new TimetableSourceDriftAuditEvent(
            Id,
            priorStatus,
            snapshot.SnapshotId,
            snapshot.SourceFingerprint,
            currentSourceFingerprint,
            reason,
            actorId,
            DateTime.UtcNow,
            priorApproval);

        _sourceDriftEvents.Add(sourceDrift);
        Status = TimetableVersionStatus.Draft;
        CurrentApproval = null;
        SubmittedByUserId = null;
        SubmittedAtUtc = null;
        ReviewedByUserId = null;
        ReviewedAtUtc = null;
        ApprovalReason = null;
    }

    public void Publish(
        Guid schoolPrincipalId,
        string currentSourceFingerprint,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Approved);
        EnsureActor(schoolPrincipalId, nameof(schoolPrincipalId));

        var snapshot = RequireSnapshot();
        if (!FingerprintMatches(snapshot, currentSourceFingerprint))
        {
            ReturnStaleVersionToDraft(
                "منابع پس از تأیید تغییر کرده‌اند.",
                currentSourceFingerprint,
                schoolPrincipalId);
            throw new InvalidOperationException(
                "تأیید نامعتبر شد؛ انتشار متوقف و نسخه به Draft بازگشت.");
        }

        if (CurrentApproval is null ||
            CurrentApproval.SnapshotId != snapshot.SnapshotId ||
            !StringComparer.Ordinal.Equals(
                CurrentApproval.SourceFingerprint,
                snapshot.SourceFingerprint))
        {
            throw new InvalidOperationException(
                "تأیید به Snapshot فعلی نسخه وابسته نیست.");
        }

        EnsureSnapshotValid(snapshot);
        EnsureValid(new TimetableSolutionValidator().ValidateEntries(
            snapshot,
            _entries,
            Id));

        Status = TimetableVersionStatus.Published;
        PublishedByUserId = schoolPrincipalId;
        PublishedAtUtc = DateTime.UtcNow;
    }

    public void Archive(
        Guid actorId,
        AcademicYearStatus academicYearStatus)
    {
        EnsureActiveAcademicYear(academicYearStatus);
        EnsureStatus(TimetableVersionStatus.Published);
        EnsureActor(actorId, nameof(actorId));

        Status = TimetableVersionStatus.Archived;
        ArchivedByUserId = actorId;
        ArchivedAtUtc = DateTime.UtcNow;
    }

    public void RecordGenerationRun(Guid generationRunId)
    {
        EnsureEntriesEditable();
        if (generationRunId == Guid.Empty)
            throw new ArgumentException("شناسه اجرای تولید الزامی است.");

        LastGenerationRunId = generationRunId;
    }

    public TimetableGenerationQualityResult CreateGenerationQualityResult()
    {
        var distributions = _entries
            .GroupBy(entry => new
            {
                entry.ClassSectionId,
                entry.GradeSubjectId,
                entry.SubjectId
            })
            .Select(group =>
            {
                var orderedByDay = group.GroupBy(entry => entry.SchoolDay);
                var consecutiveCount = orderedByDay.Sum(day =>
                {
                    var ordered = day
                        .OrderBy(entry => entry.PeriodNumber)
                        .ToArray();
                    var count = 0;
                    for (var index = 1; index < ordered.Length; index++)
                    {
                        if (ordered[index].SubjectId ==
                                ordered[index - 1].SubjectId &&
                            ordered[index].PeriodNumber ==
                                ordered[index - 1].PeriodNumber + 1)
                        {
                            count++;
                        }
                    }
                    return count;
                });

                return new TimetableSubjectDistributionResult(
                    group.Key.ClassSectionId,
                    group.Key.SubjectId,
                    group.Count(),
                    group.Select(entry => entry.SchoolDay).Distinct().Count(),
                    consecutiveCount);
            })
            .ToArray();

        return new TimetableGenerationQualityResult(distributions);
    }

    public bool IsImmutable() =>
        Status is TimetableVersionStatus.Published or
            TimetableVersionStatus.Archived;

    public void EnsureEditable() => EnsureEntriesEditable();

    private TimetableEntry CreateEntry(TimetableEntryDraft draft) =>
        new(Guid.NewGuid(), Id, SchoolId, AcademicYearId, draft, DateTime.UtcNow);

    private void EnsureNoLocalConflict(
        TimetableEntry candidate,
        Guid? excludedEntryId)
    {
        foreach (var entry in _entries)
        {
            if (entry.Id == excludedEntryId)
                continue;

            if (entry.ClassSectionId == candidate.ClassSectionId &&
                entry.SchoolDay == candidate.SchoolDay &&
                entry.TimetablePeriodId == candidate.TimetablePeriodId)
            {
                throw new InvalidOperationException(
                    "برای صنف در این روز و دوره ردیف تکراری وجود دارد.");
            }

            if (entry.SchoolDay == candidate.SchoolDay &&
                ((entry.ClassSectionId == candidate.ClassSectionId) ||
                 entry.TeacherId == candidate.TeacherId) &&
                entry.Overlaps(candidate.StartTime, candidate.EndTime))
            {
                throw new InvalidOperationException(
                    "ردیف با برنامه زمانی صنف یا استاد هم‌پوشانی دارد.");
            }
        }
    }

    private void EnsureEntriesEditable()
    {
        if (Status is not (
                TimetableVersionStatus.Draft or
                TimetableVersionStatus.Generated))
        {
            throw new InvalidOperationException(
                "ردیف‌ها فقط در Draft یا Generated قابل ویرایش هستند.");
        }
    }

    private void EnsureDraft() => EnsureStatus(TimetableVersionStatus.Draft);

    private void EnsureStatus(TimetableVersionStatus expectedStatus)
    {
        if (Status != expectedStatus)
            throw new InvalidOperationException(
                $"عملیات در وضعیت {Status} مجاز نیست.");
    }

    private void EnsureSnapshotContext(TimetableSnapshot snapshot)
    {
        snapshot.EnsureMatches(SchoolId, AcademicYearId);

        if (snapshot.TimetableVersionId != Id)
            throw new InvalidOperationException(
                "Snapshot متعلق به این نسخه تقسیم اوقات نیست.");

        if (snapshot.TimetableSettingsId != TimetableSettingsId)
            throw new InvalidOperationException(
                "Snapshot به تنظیمات این نسخه تعلق ندارد.");
    }

    private void RegisterSnapshot(
        TimetableSnapshot snapshot,
        Guid actorId,
        string reason,
        Guid? previousSnapshotId = null)
    {
        if (_snapshotHistory.Any(item => item.SnapshotId == snapshot.SnapshotId))
            return;

        if (_snapshotHistory.Count > 0 && previousSnapshotId is null)
            throw new InvalidOperationException(
                "Snapshot جدید باید از مسیر جایگزینی و با ثبت سابقه قبلی اضافه شود.");

        if (previousSnapshotId.HasValue &&
            !_snapshotHistory.Any(item => item.SnapshotId == previousSnapshotId.Value))
        {
            throw new InvalidOperationException(
                "Snapshot قبلی در تاریخچه این نسخه ثبت نشده است.");
        }

        _snapshotHistory.Add(new TimetableSnapshotHistoryEntry(
            Id,
            snapshot.SnapshotId,
            _snapshotHistory.Count + 1,
            snapshot.CapturedAtUtc,
            actorId,
            reason,
            previousSnapshotId));
    }

    private void EnsureSnapshotValid(TimetableSnapshot snapshot)
    {
        var result = new TimetableSnapshotValidator().Validate(
            snapshot,
            TimetableSettingsId);
        EnsureValid(result);
    }

    private TimetableSnapshot RequireSnapshot() =>
        Snapshot ?? throw new InvalidOperationException(
            "نسخه باید Snapshot منابع داشته باشد.");

    private static void EnsureCurrentFingerprint(
        TimetableSnapshot snapshot,
        string currentSourceFingerprint)
    {
        if (!FingerprintMatches(snapshot, currentSourceFingerprint))
            throw new InvalidOperationException(
                "Fingerprint منابع تغییر کرده است؛ ابتدا revalidation یا Snapshot جدید لازم است.");
    }

    private static bool FingerprintMatches(
        TimetableSnapshot snapshot,
        string currentSourceFingerprint)
    {
        return !string.IsNullOrWhiteSpace(currentSourceFingerprint) &&
               StringComparer.Ordinal.Equals(
                   snapshot.SourceFingerprint,
                   currentSourceFingerprint);
    }

    private static void EnsureValid(TimetableValidationResult result)
    {
        if (!result.IsValid)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, result.Errors));
    }

    private static void EnsureActor(Guid actorId, string parameterName)
    {
        if (actorId == Guid.Empty)
            throw new ArgumentException("شناسه عامل الزامی است.", parameterName);
    }

    private void EnsureActiveAcademicYear(
        AcademicYearStatus academicYearStatus)
    {
        if (academicYearStatus != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "عملیات جدول اوقات فقط برای سال تعلیمی فعال مجاز است.");
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نسخه الزامی است.");
        if (name.Trim().Length > 150)
            throw new ArgumentException(
                "نام نسخه نمی‌تواند بیشتر از ۱۵۰ حرف باشد.");
    }
}
