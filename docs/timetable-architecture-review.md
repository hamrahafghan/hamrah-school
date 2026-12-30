# HAMRAH SCHOOL Timetable Architecture Review

This document specifies the corrected Timetable domain, validation, generation, and workflow architecture.

## A. Corrected entity contracts

The existing `School`, `AcademicYear`, `ClassSection`, `Teacher`, `GradeSubject`, `TeacherAssignment`, and `PrimaryClassroomAssignmentGroup` remain the source entities. None is recreated or given new Timetable responsibilities. `AcademicYear` and its lifecycle are reused unchanged.

The contracts below are the corrected design, not claims about the current implementation. All IDs are `Guid`; optional IDs use `Guid?`; persisted timestamps are UTC. Local constructor invariants throw `ArgumentException` or `ArgumentOutOfRangeException`; invalid lifecycle operations throw `InvalidOperationException`. Cross-entity validation returns readiness issues/results rather than trying to enforce everything in constructors.

```csharp
public enum TimetableSchoolDay { Day1 = 1, Day2, Day3, Day4, Day5, Day6 }

public enum TimetableVersionStatus
{
    Draft, Generated, Submitted, Approved, Rejected, Published, Archived
}

public enum TimetableGenerationLifecycleStatus
{
    Running, Completed, Cancelled, Failed
}

public enum TimetableSolverStatus
{
    Optimal, Feasible, Infeasible, Unknown, ModelInvalid, TimedOut
}

public enum TimetableEntrySourceKind
{
    PrimaryClassroomAssignment, TeacherAssignment
}

public enum TimetableReadinessSeverity { Error, Warning, Information }
```

`TimetableReadinessIssueCode` remains the issue classification enum; add codes only for specific readiness conditions required by these rules.

### Current school configuration

`TimetableSettings` is a school-level aggregate root. It has **no `AcademicYearId`**. V1’s six school days and 45-minute period duration are fixed hard rules, not freely variable configuration values. Shifts, periods, and breaks are the configurable parts.

```csharp
public sealed class TimetableSettings
{
    public Guid Id { get; }
    public Guid SchoolId { get; }
    public int SchoolDayCount { get; }             // exactly 6
    public int PeriodDurationMinutes { get; }       // exactly 45
    public bool IsActive { get; }
    public DateTime CreatedAtUtc { get; }
    public DateTime? UpdatedAtUtc { get; }
    public IReadOnlyList<TimetableShift> Shifts { get; }

    public TimetableSettings(Guid schoolId);

    public void AddShift(TimetableShift shift);
    public void ReplaceShift(TimetableShift shift);
    public void RemoveOrDeactivateShift(Guid shiftId);
    public void Activate();
    public void Deactivate();
}
```

The settings aggregate validates that shifts belong to the same settings and school. Shift/period/break edits are current-configuration changes; they never mutate a version snapshot.

```csharp
public sealed class TimetableShift
{
    public Guid Id { get; }
    public Guid TimetableSettingsId { get; }
    public Guid SchoolId { get; }
    public string Name { get; }
    public int SortOrder { get; }
    public TimeOnly? StartTime { get; }
    public TimeOnly? EndTime { get; }
    public bool IsActive { get; }
    public IReadOnlyList<TimetablePeriod> Periods { get; }
    public IReadOnlyList<TimetableBreak> Breaks { get; }

    public TimetableShift(
        Guid settingsId, Guid schoolId, string name, int sortOrder,
        TimeOnly? startTime, TimeOnly? endTime);

    public void AddPeriod(TimetablePeriod period);
    public void ReplacePeriod(TimetablePeriod period);
    public void AddBreak(TimetableBreak breakTime);
    public void ReplaceBreak(TimetableBreak breakTime);
    public void ValidateSchedule();
    public void Activate();
    public void Deactivate();
}
```

A shift’s optional start/end times must either both be supplied or both be absent; supplied times must be ordered. `ValidateSchedule` enforces unique period numbers and IDs within the shift, no overlapping periods, and no active break overlapping an active period. Intervals are half-open: `[start, end)`. Therefore, periods or breaks may touch at endpoints without overlapping.

```csharp
public sealed class TimetablePeriod
{
    public Guid Id { get; }
    public Guid TimetableShiftId { get; }
    public int PeriodNumber { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public bool IsActive { get; }

    public TimetablePeriod(
        Guid shiftId, int periodNumber, TimeOnly startTime, TimeOnly endTime);

    public bool Overlaps(TimeOnly start, TimeOnly end);
}
```

Periods have positive unique numbers within their shift, ordered times, and exactly 45 minutes. No two periods in the shift may overlap; two periods where one ends exactly when the next starts are valid.

```csharp
public sealed class TimetableBreak
{
    public Guid Id { get; }
    public Guid TimetableShiftId { get; }
    public string Name { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public int? AfterPeriodNumber { get; }
    public bool IsActive { get; }

    public TimetableBreak(
        Guid shiftId, string name, TimeOnly startTime, TimeOnly endTime,
        int? afterPeriodNumber);

    public bool Overlaps(TimeOnly start, TimeOnly end);
}
```

A break has a nonempty name and an ordered time range. A break is not a lesson and is never included in curriculum-session or teacher-capacity counts.

### Teacher capacity units

Each lesson is 45 minutes. In the Timetable module, one teaching “hour” means one 45-minute lesson session; capacity and curriculum calculations use integer session counts only. Do not convert sessions to 60-minute hours or divide/multiply capacity values by 45 or 60.

Preserve the existing property name `Teacher.WeeklyTeachingHours`; do not rename it. Its value is interpreted by Timetable as the teacher’s number of lesson sessions per week. `SchoolPrincipal` sets and edits this value independently for each teacher; it is a teacher-level source value, not a `TimetableSettings` value or a per-shift capacity. The minimum valid capacity is 3 sessions/week, the suggested default range when defining or preparing a teacher’s capacity is 24–30 sessions/week (not a mandatory workload or capacity), and the maximum permitted capacity is 36 sessions/week. The UI label is **«جلسه در هفته»**. The same teacher capacity is shared across all school shifts and sections; changing shifts never grants additional capacity. Supervisor lessons count once toward that weekly session capacity.

For example, 18 sessions in one shift plus 12 in another consume 30 sessions of the same weekly capacity; 36 total sessions is permitted when configured, while 37 is invalid. These are session counts, not 60-minute-hour totals. Capacity is a maximum only; no minimum teaching workload or personal time-availability constraint is implied.

### Academic-year assignments

```csharp
public sealed class ClassSectionShiftAssignment
{
    public Guid Id { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid TimetableShiftId { get; }
    public bool IsActive { get; }
    public DateTime AssignedAtUtc { get; }
    public DateTime? ChangedAtUtc { get; }

    public ClassSectionShiftAssignment(
        Guid schoolId, Guid academicYearId,
        Guid classSectionId, Guid shiftId);

    public void ChangeShift(Guid shiftId);
    public void Activate();
    public void Deactivate();
}
```

The database and readiness validator enforce exactly one active assignment for each section/year. One shift may serve multiple sections. The assignment must refer to a section and shift belonging to the same school; only Active academic years permit changes.

```csharp
public sealed class ClassSupervisorAssignment
{
    public Guid Id { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid TeacherId { get; }
    public Guid TeacherAssignmentId { get; }
    public bool IsActive { get; }
    public DateTime AssignedAtUtc { get; }
    public DateTime? ChangedAtUtc { get; }

    public ClassSupervisorAssignment(
        Guid schoolId, Guid academicYearId, Guid classSectionId,
        Guid teacherId, Guid teacherAssignmentId);

    public void ChangeTeacher(Guid teacherId, Guid teacherAssignmentId);
    public void Activate();
    public void Deactivate();
}
```

This persisted entity is **only** for grades 4–12. The effective supervisor is derived from that section’s `PrimaryClassroomAssignmentGroup` for grades 1–3. Grades 1–3 have **no** `ClassSupervisorAssignment` row. An active effective supervisor is resolved exactly once per section/year by the readiness validator.

### Version and entries

```csharp
public sealed class TimetableVersion
{
    public Guid Id { get; }
    public Guid TimetableSettingsId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public int VersionNumber { get; }
    public string Name { get; }
    public TimetableVersionStatus Status { get; }
    public TimetableSnapshot? Snapshot { get; }
    public TimetableApproval? CurrentApproval { get; }
    public IReadOnlyList<TimetableEntry> Entries { get; }

    public TimetableVersion(
        Guid settingsId, Guid schoolId, Guid academicYearId,
        int versionNumber, string name);

    public Guid AddEditableEntry(TimetableEntryDraft draft);
    public void ReplaceEditableEntry(Guid entryId, TimetableEntryDraft draft);
    public void RemoveEditableEntry(Guid entryId);
    public void SelectGeneratedProposal(
        Guid schoolPrincipalId, TimetableSnapshot sourceSnapshot,
        TimetableProposal proposal);
    internal void ReplaceSourceSnapshotAfterRevalidation(
        TimetableSnapshot currentSnapshot);
    internal void ReturnStaleVersionToDraft(string reason);
    public void Rename(string name);
    public void SubmitForReview(Guid schoolPrincipalId);
    public void Approve(Guid educationSupervisorId, string? reason);
    public void Reject(Guid educationSupervisorId, string reason);
    public void ReturnRejectedVersionToDraft(Guid schoolPrincipalId);
    public void Publish(Guid schoolPrincipalId);
    public void Archive(Guid actorId);
}

public sealed class TimetableApproval
{
    public Guid SnapshotId { get; }
    public string SourceFingerprint { get; }
    public Guid EducationSupervisorId { get; }
    public DateTime ApprovedAtUtc { get; }
    public string? Reason { get; }

    public TimetableApproval(
        Guid snapshotId, string sourceFingerprint,
        Guid educationSupervisorId, DateTime approvedAtUtc, string? reason);
}
```

The version is the exclusive owner of its entries; an entry cannot belong to two versions. Selecting a validated proposal stores its immutable source Snapshot and materializes the proposal as Version-owned entries. `Draft` and `Generated` entries are editable only through the Version; `Submitted`, `Approved`, `Published`, and `Archived` entries are not. `Rejected` itself is not editable: it may transition back to `Draft` for correction, or the SchoolPrincipal may create a new version.

An `Approved` version has a `CurrentApproval` bound to both its exact `SnapshotId` and `SourceFingerprint`, in addition to the approving EducationSupervisor and decision time. That approval is valid only for that source basis. `Publish` requires Approved status, a matching current source fingerprint, and an approval whose Snapshot ID and fingerprint exactly match the Version’s current Snapshot. Every Version entry is validated against the source resources in that Snapshot: school, academic year, settings, subject, teacher, active valid source assignment, aggregate weekly capacity, section shift assignment, configured shift and period, and break exclusion/no overlap. No Entry IDs or values are stored in or compared against an Entries collection in the Snapshot. The only transition from `Published` is `Published → Archived`, performed atomically with publication of its replacement.

The version enum remains exactly `Draft`, `Generated`, `Submitted`, `Approved`, `Rejected`, `Published`, and `Archived`; no stale-specific status is added. The approved forward path remains `Draft → Generated → Submitted → Approved → Published → Archived`. Human rejection remains `Submitted → Rejected → Draft` for correction, or creation of a new Draft version. Generation records the SchoolPrincipal-selected proposal in the version and changes its status from Draft to Generated. A principal may edit Version entries while Generated and before submitting; no Entry edit is permitted after submission or approval. A source-fingerprint mismatch while Submitted or Approved uses the controlled stale-return paths below; those paths invalidate the submission/approval and require the existing forward review path again. The only transition from Published is to Archived.

`SchoolPrincipal` is responsible for settings, independently setting and editing each teacher’s weekly capacity, preparation, generation, selecting a proposal, submission for review, and final publication. `EducationSupervisor` reviews only Submitted versions and approves or rejects them; rejection requires a reason. `SystemAdmin` may perform permitted oversight and administrative operations but cannot bypass readiness/solution validation, authorization, or lifecycle transitions. Audit logging records actor, action, version/year/settings identity, UTC timestamp, and outcome for settings and teacher-capacity changes, generation and proposal selection, submission, review decisions (including rejection reason), publication, archiving, and permitted SystemAdmin actions. Each approval record captures its Snapshot ID and source fingerprint. If the approval is invalidated, the audit trail retains the prior decision, invalidation reason, old/new fingerprints, and the later review decision; revalidation also records its fingerprints and result.

Allowed version transitions are exactly:

| From | To | Actor/condition |
|---|---|---|
| New | Draft | Version creation |
| Draft | Generated | SchoolPrincipal selects a validated generated proposal |
| Generated | Submitted | SchoolPrincipal submits after current-fingerprint and readiness/solution checks pass |
| Submitted | Approved | EducationSupervisor approves after current-fingerprint and readiness/solution checks pass; bind approval to current Snapshot ID and fingerprint |
| Submitted | Rejected | EducationSupervisor rejects with a required reason |
| Submitted | Draft | Workflow detects a changed source fingerprint before approval; withdraw the submission and return the version for correction |
| Rejected | Draft | SchoolPrincipal returns it for correction; alternatively create a new Draft version |
| Approved | Draft | Workflow detects a changed source fingerprint; invalidate the bound approval and return the version for correction and a new review |
| Approved | Published | SchoolPrincipal publishes only when current fingerprint, approved Snapshot ID, and approval fingerprint all match and all checks pass |
| Published | Archived | Atomic replacement publication workflow |

These are the complete allowed transitions; `ReturnStaleVersionToDraft` accepts only a stale Submitted or Approved version. No direct transition from stale Submitted or Approved to Published is permitted. For a stale Submitted version, the workflow must first return it to Draft; after source revalidation and any correction, the SchoolPrincipal selects a validated proposal (Draft → Generated) and submits it again for EducationSupervisor review. For a stale Approved version, the workflow first returns it to Draft and invalidates its approval; the SchoolPrincipal must correct or regenerate, submit again, and obtain a new EducationSupervisor approval before publication. Draft and Generated support Entry edits only through the owning Version; this does not make Snapshot source facts mutable. Submitted, Approved, Published, and Archived do not allow Entry edits. Rejected must first transition to Draft, or be replaced by a new Draft version, before any correction. Published has no transition except Archived.

```csharp
public sealed class TimetableEntry
{
    public Guid Id { get; }
    public Guid TimetableVersionId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid ClassSectionId { get; }
    public Guid ClassSectionShiftAssignmentId { get; }
    public Guid TimetableShiftId { get; }
    public Guid TimetablePeriodId { get; }
    public Guid GradeSubjectId { get; }
    public Guid TeacherId { get; }
    public TimetableSchoolDay SchoolDay { get; }
    public TimetableEntrySourceKind SourceKind { get; }
    public Guid? TeacherAssignmentId { get; }
    public Guid? PrimaryClassroomAssignmentGroupId { get; }
    public int PeriodNumber { get; }
    public TimeOnly StartTime { get; }
    public TimeOnly EndTime { get; }
    public string ShiftName { get; }
    public string SubjectName { get; }
    public string TeacherName { get; }
    public bool IsSupervisorEntry { get; }
    public DateTime CreatedAtUtc { get; }

    internal TimetableEntry(/* owning version identity plus validated slot/source */);
    public bool Overlaps(TimeOnly start, TimeOnly end);
}
```

Entries are immutable after construction. An edit replaces the entry through its owning Draft or Generated `TimetableVersion`; callers do not supply an academic-year or version status to bypass the parent’s state. Exactly one source is present: Primary source requires `PrimaryClassroomAssignmentGroupId` and no `TeacherAssignmentId`; TeacherAssignment source requires the opposite. Grade-to-source matching is a cross-entity validator responsibility, not inferable from an entry constructor alone.

`TimetableEntryDraft` is an input value object for the version’s add/replace methods; it carries the slot, section, subject, teacher, source, and supervisor-entry fields, but not the owning version/school/year identity. The aggregate supplies those identities.

### Generation run

```csharp
public sealed class TimetableGenerationRun
{
    public Guid Id { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid? TimetableVersionId { get; }
    public Guid? RequestedByUserId { get; }
    public TimetableGenerationLifecycleStatus LifecycleStatus { get; }
    public TimetableSolverStatus? SolverStatus { get; }
    public DateTime StartedAtUtc { get; }
    public DateTime? CompletedAtUtc { get; }
    public TimeSpan? Duration { get; }
    public string? FailureReason { get; }
    public string? SolverDetails { get; }
    public int ErrorCount { get; }
    public int WarningCount { get; }
    public int InformationCount { get; }

    public TimetableGenerationRun(
        Guid schoolId, Guid academicYearId,
        Guid? timetableVersionId, Guid? requestedByUserId);

    public void Complete(TimetableSolverStatus status, /* counts/details */);
    public void CompleteUnknown(/* counts, reason, details */);
    public void CompleteTimedOut(/* counts, reason, details */);
    public void Cancel(string reason);
    public void Fail(string reason, /* counts/details */);
}
```

Lifecycle transitions require Running and end in Completed, Cancelled, or Failed. Cancelled and Failed cannot transition further. Solver outcomes are separate; TimedOut is never mapped to Infeasible. All academic-year-specific timetable operations require an Active academic year. Closed academic years are permanently read-only and cannot be reopened for timetable changes; Superseded years are also read-only. Workflow validation rejects generation for a Closed/Superseded year or a Published/Archived target version.

### Approved CP-SAT generation architecture

Google OR-Tools with CP-SAT is the approved and required timetable generation engine; it is not an optional implementation choice. `OrToolsTimetableEngine` implements `ITimetableGenerator`. `TimetableInputBuilder` creates a solver input/model from the validated immutable source snapshot; the engine does not query or mutate persistence entities. Every candidate returned by CP-SAT is independently checked by `TimetableSolutionValidator` before it can be returned as a proposal or considered for publication.

```csharp
public interface ITimetableGenerator
{
    Task<TimetableGenerationResult> GenerateAsync(
        TimetableGenerationRequest request,
        CancellationToken cancellationToken);
}

public sealed class OrToolsTimetableEngine : ITimetableGenerator
{
    public Task<TimetableGenerationResult> GenerateAsync(
        TimetableGenerationRequest request,
        CancellationToken cancellationToken);
}

public sealed class TimetableInputBuilder
{
    public TimetableSolverInput Build(TimetableSnapshot snapshot);
}

public sealed class TimetableSolutionValidator
{
    public TimetableSolutionValidationResult ValidateProposal(
        TimetableSnapshot snapshot,
        TimetableProposal proposal);

    public TimetableSolutionValidationResult ValidateEntries(
        TimetableSnapshot snapshot,
        IReadOnlyList<TimetableEntry> entries);
}
```

`TimetableGenerationRequest` carries the immutable source snapshot, requested solver time limit, and worker count. `TimetableInputBuilder` supplies only source facts from that snapshot to CP-SAT; no Version entries are part of the solver input. Every proposal is validated against the snapshot before being returned. When SchoolPrincipal selects a proposal, `TimetableVersion` converts it to its own Entries and validates those entries against the same snapshot. WorkerCount defaults to `1`; it is configurable per generation request and bounded by deployment configuration. The time limit is configurable. Cancellation is propagated through the generator to stop the solver; a user cancellation sets lifecycle status to Cancelled and is not relabeled as a timeout or infeasibility.

CP-SAT enforces as hard constraints: every active subject’s exact approved weekly session count; daily and weekly period counts; each teacher’s configured weekly session capacity is valid in the range 3–36 (suggested default range 24–30, not mandatory), and the teacher’s total assigned sessions across every shift do not exceed that capacity; real clock-time teacher and section conflict avoidance across shifts; supervisor teaching period one on all six days; valid source/grade assignments; configured periods and shifts; and break exclusion/no lesson-break overlap. The independent solution validator rechecks these rules without trusting CP-SAT’s output or status.

Subject sessions spread across different days, balancing teachers’ daily loads, and reducing teacher idle gaps are **objective preferences only**. They must not be encoded as hard constraints or cause rejection of a timetable that satisfies every hard rule. Consecutive subject sessions are explicitly allowed. The quality objective may rank valid proposals but cannot make a feasible hard-constraint solution invalid.

The engine returns at most three distinct, independently validated proposals. Distinctness is determined by a canonical, order-independent signature of the proposal’s section/day/period/subject/teacher/source assignments. The engine adds exclusion constraints between accepted proposals and uses one shared configured time budget for the generation request. If fewer than three distinct valid proposals are found before the solver finishes or the time budget expires, it returns the valid proposals found; it never pads the result with duplicates or invalid candidates. A candidate rejected by the independent validator is never exposed or publishable; it indicates an engine/model defect and must not be reported as Infeasible.

Map solver results explicitly:

| CP-SAT / request outcome | `TimetableSolverStatus` | Rule |
|---|---|---|
| Proved optimal solution | `Optimal` | Candidate(s) still require independent validation. |
| Valid incumbent found, including an incumbent when the time limit is reached | `Feasible` | Validate before returning. |
| CP-SAT proves no solution exists under the hard constraints | `Infeasible` | Never infer this from elapsed time, cancellation, or lack of an incumbent before a deadline. |
| Search ends without a conclusive result and the configured deadline did not expire | `Unknown` | Preserve solver details. |
| CP-SAT reports an invalid model | `ModelInvalid` | Treat as a model construction defect, not timetable infeasibility. |
| Configured solver deadline expires without a validated feasible incumbent | `TimedOut` | A distinct solver outcome; never translate to `Infeasible`. |
| User requests cancellation | Solver status may remain unset/last-known; lifecycle is `Cancelled` | Do not relabel user cancellation as timeout or infeasibility. |

The lifecycle status remains `Running`, `Completed`, `Cancelled`, or `Failed`, independent of the solver status. A time-limited run with no incumbent completes with solver status TimedOut; a user-cancelled run has lifecycle Cancelled. An independently rejected solver candidate is not an Infeasible outcome.

The deployment target is .NET 10 on Windows and Linux, including offline installation: ship the required managed/native OR-Tools assets for each supported runtime so solving does not require network access. Default WorkerCount 1 and a configurable time limit keep resource use bounded for machines with 4 GB RAM. Platform package compatibility and low-memory behavior require build/acceptance tests on both operating systems; no performance guarantee is implied without those tests.

### Readiness issue and report

```csharp
public sealed class TimetableReadinessIssue
{
    public TimetableReadinessIssueCode Code { get; }
    public TimetableReadinessSeverity Severity { get; }
    public string Title { get; }
    public string Description { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public Guid? ClassSectionId { get; }
    public Guid? SubjectId { get; }
    public Guid? TeacherId { get; }
    public string? SuggestedResolution { get; }
    public DateTime DetectedAtUtc { get; }

    public TimetableReadinessIssue(/* fields above, optional UTC timestamp */);
}

public sealed class TimetableReadinessReport
{
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public DateTime CheckedAtUtc { get; }
    public bool IsReady { get; }
    public int ErrorCount { get; }
    public int WarningCount { get; }
    public int InformationCount { get; }
    public IReadOnlyList<TimetableReadinessIssue> Issues { get; }

    public TimetableReadinessReport(
        Guid schoolId, Guid academicYearId,
        IReadOnlyList<TimetableReadinessIssue> issues,
        DateTime? checkedAtUtc = null);
}
```

Issue construction requires nonempty IDs, code, severity, title, and description; optional related IDs must not be `Guid.Empty`. Issue and report timestamps must be UTC (or a supplied local timestamp is converted to UTC; `Unspecified` is rejected). A resolution is nullable when none is actionable; readiness rules should provide it when an error has an actionable resolution. The report defensively copies issues, derives all severity counts from them, and sets `IsReady` exactly to `ErrorCount == 0`.

## B. Immutable snapshot contracts

`TimetableSnapshot` is owned by one `TimetableVersion` and contains no reference to mutable `TimetableSettings`, `TimetableShift`, `TimetablePeriod`, `TimetableBreak`, curriculum, assignment, or supervisor entities.

```csharp
public sealed class TimetableSnapshot
{
    public Guid SnapshotId { get; }
    public Guid TimetableSettingsId { get; }
    public Guid SchoolId { get; }
    public Guid AcademicYearId { get; }
    public DateTime CapturedAtUtc { get; }
    public string SourceFingerprint { get; }
    public TimetableSnapshotSettings Settings { get; }
    public IReadOnlyList<TimetableSnapshotShift> Shifts { get; }
    public IReadOnlyList<TimetableSnapshotBreak> Breaks { get; }
    public IReadOnlyList<TimetableSnapshotGradeSubject> CurriculumSubjects { get; }
    public IReadOnlyList<TimetableSnapshotTeacherCapacity> TeacherCapacities { get; }
    public IReadOnlyList<TimetableSnapshotTeacherAssignment> TeacherAssignments { get; }
    public IReadOnlyList<TimetableSnapshotPrimaryAssignment> PrimaryAssignments { get; }
    public IReadOnlyList<TimetableSnapshotSupervisor> Supervisors { get; }
    public IReadOnlyList<TimetableSnapshotClassSectionShift> SectionShifts { get; }

    internal TimetableSnapshot(/* immutable source copies and fingerprint */);
}

public sealed class TimetableSnapshotTeacherCapacity
{
    public Guid TeacherId { get; }
    public string TeacherName { get; }
    public int WeeklyTeachingHours { get; } // 45-minute lesson sessions/week

    public TimetableSnapshotTeacherCapacity(
        Guid teacherId, string teacherName, int weeklyTeachingHours);
}
```

Snapshot value objects have get-only properties and constructors that validate their local values. Every collection is copied on input and exposed read-only; nested period collections are also copied. Captured content is:

- Settings record ID, school ID, six-day count, and 45-minute duration.
- Every relevant shift’s ID, name, order, optional boundaries, and periods.
- Break IDs, shift ownership, names, times, and optional `AfterPeriodNumber`.
- Active curriculum facts: grade-subject ID, subject ID, grade, approved weekly lesson-session count, active state, and names/codes needed for historical display. Existing curriculum values are interpreted as counts of 45-minute sessions in Timetable; no 60-minute conversion is performed.
- One immutable capacity/identity fact per relevant teacher, keyed by Teacher ID and copied from the teacher identity/display value and existing `Teacher.WeeklyTeachingHours` value (sessions/week, valid range 3–36; suggested defaults 24–30 are not mandatory).
- Valid assignment facts: assignment IDs, school/year/section/teacher/subject identities, references to the copied teacher capacity fact, and active state.
- Primary classroom assignment IDs and their school/year/section/teacher facts and references to the same copied teacher capacity fact; capacity uses the same weekly session units.
- Explicit supervisor assignment facts for grades 4–12. For grades 1–3, the primary assignment snapshot is the supervisor source; a second supervisor record is not copied or created.
- Section/year/shift assignment and grade facts.

`TimetableSnapshot` contains immutable source facts only; it never stores entries, entry IDs, proposals, or entry payloads. `TimetableVersion` is the exclusive owner of its `TimetableEntry` collection. Entries are immutable value records created and replaced only through their owning Version while it is Draft or Generated. Selecting a generated proposal converts its assignments into Version-owned entries; adding, replacing, or removing entries never changes the source snapshot.

Snapshot validation checks unique source identities, ownership and school/year relationships, valid source assignments and relationships, and one valid 3–36 capacity fact per relevant teacher. Entry validation is separate: `TimetableSolutionValidator` validates the Version’s entries against the source facts in its Snapshot, including school, academic year, settings, subject, teacher, valid source assignment, aggregate teacher capacity, section shift assignment, shift, period, and break rules. Capture is performed from one consistent loaded configuration.

### Deterministic source fingerprint and revalidation

`SourceFingerprint` is captured in every immutable Snapshot as a versioned SHA-256 digest of a canonical source projection, for example `v1:sha256:<lowercase-hex>`. Build the projection from the normalized source values used by timetable generation and validation, not from timestamps. Include record type and stable IDs, ownership IDs, active state, and every effective field; encode IDs in canonical form, numbers and enums invariantly, times as their exact ticks, and strings in Unicode NFC without locale-dependent casing. Encode nulls distinctly and fields unambiguously (length-prefixed or equivalent), then sort records by record type and stable IDs before UTF-8 serialization and hashing. Exclude capture/audit timestamps and all timetable Entries and proposal data.

The fingerprint covers: effective timetable settings and identity; relevant teacher IDs and weekly capacities; active `TeacherAssignment` rows; `PrimaryClassroomAssignmentGroup` records and their relevant related rows; active curriculum/`GradeSubject` facts and approved session counts; effective class supervisors; relevant shifts and section-to-shift assignments; periods; breaks; and the in-scope school, academic-year, section, grade, subject, and teacher identity facts consumed by validation or historical display. The captured Snapshot contains the same normalized source facts represented by this digest.

Before `SubmitForReview`, `Approve`, and `Publish`, compute the current source fingerprint and compare it with the Snapshot’s `SourceFingerprint`. A mismatch blocks the attempted operation and is surfaced as a validation result/stale indicator; it must not be silently ignored or create a new lifecycle status. Apply the status-specific handling: Draft and Generated remain in their current status while revalidation is pending; a stale Submitted version is returned to Draft and its review is stopped; a stale Approved version is returned to Draft and its approval is invalidated. Published and Archived versions, Entries, approval records, and Snapshots are immutable historical records and are never refreshed or mutated.

A matching fingerprint is necessary but not sufficient: each gate also runs the applicable readiness and solution validation against the current Snapshot, and Submit/Approve/Publish proceeds only when those checks pass. The Approved-to-Draft stale return clears `CurrentApproval` from the active Version state; the immutable approval decision remains in the audit history with its bound Snapshot ID and fingerprint.

For Draft, the workflow can accept changed sources after readiness validation and, if Entries exist, solution validation against the current source facts succeeds; only then does it replace the Snapshot reference with a new immutable source capture, leaving the status Draft. For Generated, it applies readiness and solution validation to all Entries; on success it may replace the Snapshot and retain Generated, while failure leaves the prior Snapshot intact and requires Entry correction or proposal regeneration before retry. `ReplaceSourceSnapshotAfterRevalidation` is permitted only in Draft or Generated and only after successful validation.

If a mismatch is found in Submitted, the workflow first transitions Submitted → Draft and stops the pending review; it does not replace the Snapshot in Submitted. If found in Approved, the workflow first transitions Approved → Draft, invalidates the bound approval, and blocks Publish; it does not replace the Snapshot while Approved. In either case, the SchoolPrincipal then revalidates/corrects or regenerates the proposal, selects a validated proposal to reach Generated, and submits it again. EducationSupervisor must make a new approval against the replacement Snapshot and its fingerprint before Publish. The workflow records the stale return and the old/new fingerprints in the audit trail. No Snapshot object or Entry is mutated, and the workflow never replaces a Published or Archived version’s Snapshot.

## C. Aggregate boundaries

- **Settings aggregate:** one school-owned active settings root; owns shifts; each shift owns periods and breaks.
- **Teacher capacity source:** the existing `Teacher.WeeklyTeachingHours` property, independently set and edited per teacher by `SchoolPrincipal`; one value shared by every shift, captured in the version snapshot, with no per-shift capacity.
- **Section shift assignment:** academic-year-specific record; unique active assignment per section/year. A shift may serve many sections.
- **Supervisor assignment:** academic-year-specific record only for grades 4–12. Grades 1–3 resolve the supervisor from the existing primary assignment source.
- **Version aggregate:** owns entries and the immutable source snapshot. All entry additions/replacements/removals go through the version while Draft or Generated.
- **Generation run:** independent lifecycle aggregate; solver status is a result, not the lifecycle.
- **Readiness issue/report:** immutable validation output, not mutable entities with independently stored counters.
- **Validators:** stateless cross-entity domain services; constructors do not attempt database lookups or infer relationships from IDs alone.
- **Workflow service:** authorization, academic-year lifecycle checks, transaction boundary, and atomic publication/archive operation.

## D. Validation responsibility matrix

| Rule | Entity / aggregate | Snapshot validator | Solution validator | Readiness validator | Workflow service | Database |
|---|---|---|---|---|---|---|
| Settings belong to School; six days and 45 minutes | `TimetableSettings` | Verify copied settings identity/values | — | Require active valid settings | Select current active settings | FK to School; filtered unique active settings per school; checks for 6/45 |
| Shift, periods, breaks belong to settings/shift | Settings/shift aggregates enforce child IDs | Verify copied ownership and IDs | Validate lesson slots against snapshot periods/breaks | Report missing/inactive configuration | Load one consistent settings graph | FKs; unique period number per shift; time checks |
| Period uniqueness and overlap; lesson duration | Period local duration; shift validates duplicate and overlap | Reject invalid copied period graph | Validate every used slot | Report configuration errors | — | Unique `(ShiftId, PeriodNumber)`; duration/overlap needs validation beyond ordinary unique constraints |
| Break does not overlap lesson | Break owns its interval; shift config validation | Verify copied break/shift facts | Reject any entry overlapping a break | Report invalid active break setup | — | FK/time checks; overlap requires validator or trigger |
| Exactly one active section shift per year | Assignment local IDs | Verify one active assignment per section/year and matching school | Ensure each section’s entries use it | Report missing/multiple assignments | Reject changes for non-Active year | Filtered unique `(AcademicYearId, ClassSectionId)` where active |
| Grade-specific source and supervisor | Entry enforces one source kind; upper-grade supervisor entity | Verify copied source IDs and grade compatibility | Verify each Version entry’s source and supervisor teacher against Snapshot facts | Resolve one effective supervisor/section | Ensure assignment sources are current and valid | FKs/check for source-kind one-of; grade match requires cross-entity validation |
| Daily counts and six-day schedule | — | Check captured six-day source | Validate Version entries: exactly 4/5/6 entries each day per grade band; all six days present | Report source/setup issues, not generated-slot outcomes | Only Active year can be generated | Unique entry slot; daily totals require validator |
| Exact active curriculum sessions | — | Copy active curriculum session counts | Count Version entries by section and active GradeSubject; equal approved weekly sessions | Verify usable active curriculum exists | Do not publish invalid solution | FK to GradeSubject; exact counts require validator |
| Breaks excluded from totals | — | Preserve breaks separately from entries | Count Version entries only; reject any entry overlapping a Snapshot break | — | — | Entries are lesson rows; no break row contributes to count |
| Supervisor period 1 all six days | — | Capture resolved supervisor source | First-period teacher on each of six days must be the effective supervisor; mark that lesson as supervisor entry | Require exactly one effective supervisor per section | — | Unique active upper-grade supervisor; six-day coverage requires validator |
| Teacher capacity shared across shifts | `Teacher.WeeklyTeachingHours`; SchoolPrincipal sets/edits each teacher independently | Capture one immutable capacity value per teacher as sessions/week | Validate the snapshot/current capacity being checked is 3–36 (suggested defaults 24–30 are not mandatory); sum sessions across all sections/shifts including supervisors, and require total assigned sessions ≤ configured capacity | Require a configured valid capacity; report missing/out-of-range values and detect changes from the version fingerprint before approval/publication | Authorize SchoolPrincipal capacity edits; require revalidation against current capacity or a new version after source changes | FK/source integrity; aggregate capacity requires validator |
| Teacher capacity report | — | Historical report uses the version’s copied capacity | Report each teacher’s configured capacity, assigned weekly sessions across all shifts, and remaining capacity; include supervisor sessions once | Current readiness report identifies invalid capacity sources | Preserve snapshot values for historical reports | Derived report; no separate capacity entity required |
| Teacher and section clock conflicts | `TimetableEntry.Overlaps` supplies half-open interval predicate | Validate copied period times | Reject overlapping Version entries for the same teacher or section/day, across shifts | — | — | Slot uniqueness helps; arbitrary time overlap requires validator |
| Entry/version/school/year consistency | Version aggregate creates entries with its own IDs | Verify source Snapshot identity and ownership | Validate Version entry version/school/year/settings identity and all referenced source facts | — | Load Version, Snapshot, year, and school consistently | Composite FKs from entry to version, section, shift assignment, and period |
| Deterministic source fingerprint | Immutable `SourceFingerprint` on Snapshot | Recompute canonical fingerprint from current normalized sources | — | Surface source changes as stale validation results | Compare before Submit, Approve, and Publish; apply the status-specific stale return/revalidation path; never publish stale Approved data | Source hash/revision is not inferred from timestamps |
| EducationSupervisor approval source binding | `TimetableApproval` records Snapshot ID, source fingerprint, reviewer, and decision time | Ensure Snapshot identity/fingerprint is the reviewed source basis | — | — | Publish only when current fingerprint and current approval’s Snapshot ID/fingerprint match; invalidate on source drift and require new review | Preserve prior approval/invalidation in audit history |
| CP-SAT engine and input construction | — | Supply immutable source-only Snapshot | Independently validate each proposal and selected Version entries against Snapshot facts | Validate readiness before solving | Invoke `ITimetableGenerator` implemented by `OrToolsTimetableEngine`; build input with `TimetableInputBuilder` | No solver logic in persistence |
| Three distinct valid proposals maximum | — | Provide stable source fingerprint/data | Validate every proposal; reject duplicates and invalid candidates | — | Return 0–3 distinct valid candidates; use exclusion constraints and one shared time budget | No database constraint |
| Solver hard constraints | — | Supply curriculum session counts, assignments, periods, shifts, breaks, session capacity and supervisor facts | Independently recheck all hard constraints | Reject missing/invalid source configuration before generation | OrTools CP-SAT enforces hard rules; never trust solver status as validation | Constraints requiring cross-row counts remain validator checks |
| Soft generation preferences | — | — | Never reject a candidate for a soft objective score | — | CP-SAT objective may prefer day spread, balanced teacher daily load, and fewer idle gaps; consecutive sessions remain allowed | No hard constraint or database check |
| Solver configuration and cancellation | — | — | Validate any returned incumbent | — | WorkerCount defaults to 1; configurable time limit; cancellation stops the active solve and sets lifecycle Cancelled | Record configuration/result details as run metadata |
| Version lifecycle/immutability | `TimetableVersion` exclusively owns immutable entries; Snapshot owns source facts only | Validate source Snapshot before use | Validate Version entries against Snapshot before publish | — | On source drift, Submitted → Draft stops review; Approved → Draft invalidates approval; correct/regenerate, resubmit, and reapprove before publish. Preserve all other statuses/roles and atomic archive | Unique published version per school/year; consider DB guard against direct mutation |
| Active-year operations and authorization | — | — | — | — | Enforce Active year; SchoolPrincipal manages settings, teacher capacities, preparation, generation/selection/submission/publication; EducationSupervisor reviews Submitted; SystemAdmin oversight cannot bypass validation; Closed years are permanently read-only and Superseded years are read-only | AcademicYear FK; lifecycle check remains in workflow |
| Atomic publication and prior-version archive | Version transitions enforce valid individual states | Validate before transition | Require valid solution and approval bound to current Snapshot ID/fingerprint | Require readiness and current-source fingerprint match | One transaction: publish new + archive old; rollback both on any failure | Unique filtered published-version index; transaction/locking required |
| Audit logging | — | — | Record validation outcome | Record readiness result | Log actor, action, UTC time, version/settings/year, approval Snapshot ID/fingerprint, invalidation reason, old/new fingerprints, revalidation outcome, and subsequent review decision for configuration and workflow operations | Persist audit trail under the approved audit-log architecture |
| Readiness IDs, timestamps, counts | Issue/report constructors | — | — | Produce immutable report; counts derived, ready iff zero errors | — | Optional persistence constraints; no independent per-issue counters |

The CP-SAT objective may prefer subject sessions on different days, balanced teacher daily loads, and fewer teacher idle gaps. These are **soft preferences only**: the solution validator rejects only hard-rule violations, never a valid timetable because its quality score is lower. Consecutive lessons remain allowed.

## E. Foreign keys, indexes, and database constraints

Required future persistence constraints; none are being created now:

- `TimetableSettings.SchoolId → School.Id`; filtered unique index on `SchoolId WHERE IsActive = 1`.
- `TimetableShift.TimetableSettingsId → TimetableSettings.Id`; candidate key `(Id, SchoolId)`; unique `(TimetableSettingsId, SortOrder)`. Whether shift names must be unique within settings remains an open decision for the user and is not decided here.
- `TimetablePeriod.TimetableShiftId → TimetableShift.Id`; unique `(TimetableShiftId, PeriodNumber)` and candidate key `(Id, TimetableShiftId)`.
- `TimetableBreak.TimetableShiftId → TimetableShift.Id`.
- `ClassSectionShiftAssignment` has FKs to School, AcademicYear, ClassSection, and TimetableShift. Add candidate key `(Id, SchoolId, AcademicYearId, ClassSectionId, TimetableShiftId)`; filtered unique `(AcademicYearId, ClassSectionId) WHERE IsActive = 1`.
- `ClassSupervisorAssignment` has FKs to School, AcademicYear, ClassSection, Teacher, and TeacherAssignment. Use a composite FK to the TeacherAssignment’s year/section/teacher identity if those columns can be targeted without changing the existing assignment model; otherwise retain its direct FK and enforce the composite identity in validators. Filtered unique `(AcademicYearId, ClassSectionId) WHERE IsActive = 1`.
- `TimetableVersion.TimetableSettingsId` references the exact settings record; composite FK `(TimetableSettingsId, SchoolId) → TimetableSettings(Id, SchoolId)`. Composite FK `(AcademicYearId, SchoolId)` to the existing AcademicYear school identity. Unique `(SchoolId, AcademicYearId, VersionNumber)` and filtered unique `(SchoolId, AcademicYearId) WHERE Status = Published`.
- `TimetableEntry` has composite FK `(TimetableVersionId, SchoolId, AcademicYearId)` to a unique version key; `(ClassSectionId, SchoolId)` to ClassSection; `(ClassSectionShiftAssignmentId, SchoolId, AcademicYearId, ClassSectionId, TimetableShiftId)` to its assignment; `(TimetablePeriodId, TimetableShiftId)` to its period; and FKs to GradeSubject and the selected source assignment. Unique `(TimetableVersionId, ClassSectionId, SchoolDay, TimetablePeriodId)`.
- Add check constraint for source-kind one-of: primary source means primary-group ID present and teacher-assignment ID null; teacher source means the reverse.
- Generation runs are indexed by `(AcademicYearId, StartedAtUtc)`; check constraints should keep lifecycle and solver status combinations consistent.
- Ordinary unique indexes cannot enforce non-overlapping intervals, daily totals, curriculum counts, teacher capacity, or six-day supervisor coverage. Those remain validator responsibilities. A DB trigger may be added later for protection from out-of-band edits to Published/Archived data; domain/workflow checks alone do not constrain arbitrary direct SQL writes.

Composite alternate keys on existing `School`, `AcademicYear`, `ClassSection`, or `TeacherAssignment` tables may be needed for strict composite FKs. Their exact feasibility must be confirmed during a later database-mapping phase without changing those domain entities.

## F. Test matrix

“Existing test” means its implementation was inspected in `TimetableCoreTests.cs`, not merely inferred from a test name. **No tests were run as part of this design-only response.**

| Test name | Scenario / expected result | Validation layer | Equivalent existing test actually found? |
|---|---|---|---|
| `TimetableSnapshot_ShouldContainOnlyImmutableSourceFacts` | Snapshot has no Entries collection or Entry IDs; selecting/replacing/removing an Entry through its Version never changes the Snapshot or its fingerprint. | Snapshot / version | **No.** |
| `TimetableVersion_ShouldMaterializeSelectedProposalAsOwnedEntries` | Selecting a validated proposal creates entries owned only by the Version and stores only source facts in Snapshot. | Version / solution validator | **No.** |
| `TimetableSnapshot_ShouldRemainUnchangedAfterSourceMutation` | Change current settings, shifts, periods, breaks, curriculum, capacity, assignments, and supervisors after capture; the immutable source values and fingerprint in the Snapshot remain unchanged. Entries are not part of the Snapshot. | Snapshot | **No.** `TimetableSnapshot_ShouldDefensiveCopyCollections` only proves the exposed collection cannot be cleared; it does not mutate source entities after capture. |
| `TimetableSourceFingerprint_ShouldBeCanonicalAndOrderIndependent` | Equivalent normalized source data in different retrieval orders produces the same versioned SHA-256 fingerprint; changing an effective value changes it. | Source fingerprint | **No.** |
| `TimetableSourceFingerprint_ShouldDetectTeacherCapacityChange` | Changing a teacher’s weekly capacity after generation changes the current fingerprint and marks the version stale. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectActiveTeacherAssignmentChange` | Adding, removing, activating, deactivating, or changing an in-scope TeacherAssignment changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectPrimaryAssignmentAndRelatedRowChange` | Changing a PrimaryClassroomAssignmentGroup or any relevant related row changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectGradeSubjectCurriculumChange` | Changing active GradeSubject/curriculum identity, state, or approved weekly sessions changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectSupervisorChange` | Changing the effective supervisor or its assignment changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectShiftOrSectionShiftChange` | Changing a relevant shift or a section-to-shift assignment changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectPeriodOrBreakChange` | Changing, adding, or removing a relevant period or break changes the current fingerprint. | Source fingerprint/readiness | **No.** |
| `TimetableSourceFingerprint_ShouldDetectSettingsChangeAfterCapture` | Changing effective timetable settings after Snapshot capture changes the current fingerprint, even if timestamps are unchanged. | Source fingerprint/readiness | **No.** |
| `TimetableWorkflow_ShouldCheckFingerprintBeforeSubmitApproveAndPublish` | Each gate compares current source fingerprint with the Snapshot; mismatch blocks the operation until all Version entries are revalidated against current sources and a new immutable Snapshot is captured, or a new version is generated. No new lifecycle status is introduced. | Workflow/readiness | **No.** |
| `TimetableWorkflow_ShouldReturnSubmittedToDraftWhenCapacityChanges` | A teacher-capacity change after Submitted changes the fingerprint, stops review, and returns the version to Draft; it must be revalidated, corrected or regenerated, and submitted again before review resumes. | Workflow/readiness | **No.** |
| `TimetableWorkflow_ShouldReturnApprovedToDraftWhenAssignmentChanges` | A teacher-assignment change after Approved invalidates the approval, blocks Publish, and returns the version to Draft for correction, resubmission, and a new EducationSupervisor approval. | Workflow/version | **No.** |
| `TimetableWorkflow_ShouldReturnApprovedToDraftWhenCurriculumChanges` | A GradeSubject/curriculum change after Approved invalidates the approval and requires the existing correction, resubmission, and reapproval path. | Workflow/version | **No.** |
| `TimetableVersion_ShouldBindApprovalToSnapshotFingerprint` | EducationSupervisor approval stores the exact Snapshot ID and SourceFingerprint; it is valid only while both match the Version’s current Snapshot. | Version/workflow | **No.** |
| `TimetableVersion_ShouldInvalidatePriorApprovalAfterSourceChange` | Source drift returns Approved to Draft and clears its current approval before any Snapshot replacement; the old approval remains auditable but cannot authorize Publish. | Version/workflow | **No.** |
| `TimetableWorkflow_ShouldBlockPublishWithDifferentFingerprint` | Publish is rejected when the current source fingerprint differs from either the approved Snapshot or the approval’s bound fingerprint; no direct Approved → Published path is allowed. | Workflow/publication | **No.** |
| `TimetableWorkflow_ShouldRequireNewApprovalAfterSourceRevalidation` | After source drift, revalidation and resubmission require a new EducationSupervisor decision bound to the replacement Snapshot before Publish. | Workflow/approval | **No.** |
| `TimetableWorkflow_ShouldAuditApprovalInvalidation` | Audit retains the previous approval, invalidation cause, old/new fingerprints, actor/time, revalidation result, and subsequent review/approval decision. | Workflow/audit log | **No.** |
| `TimetableWorkflow_ShouldKeepPublishedAndArchivedSnapshotsImmutable` | Current-source changes never refresh or mutate a Published/Archived version, its Entries, approval records, or its historical Snapshot. | Workflow/version | **No.** |
| `TimetableVersion_ShouldRequireMatchingSettingsSnapshotIdentity` | Same School/Year but different settings ID is rejected at publish. | Version / snapshot | **No.** `TimetableVersion_ShouldRejectSnapshotForDifferentContext` tests different School/Year, not settings ID. |
| `TimetableEntry_ShouldMatchOwningVersionSchoolAndYear` | Wrong version, school, or year cannot be added or published. | Version / snapshot | **No.** |
| `TimetableSolutionValidator_ShouldRejectSectionShiftPeriodMismatch` | A Version entry’s section, assigned shift, and period’s shift agree with source facts in the Snapshot. | Solution validator | **No equivalent validator test.** |
| `TimetableShift_ShouldRejectDuplicatePeriodNumber` | Duplicate period number within a shift is rejected. | Settings aggregate | **No.** |
| `TimetableShift_ShouldRejectOverlappingPeriods` | Overlapping lesson periods are rejected; endpoint-adjacent periods pass. | Settings aggregate | **No.** |
| `TimetableBreak_ShouldRejectLessonOverlap` | Break construction/configuration fails if it overlaps a lesson; endpoint adjacency passes. | Settings aggregate / snapshot | **No equivalent rejection test.** `TimetableBreak_ShouldRejectOverlapWithPeriod` was inspected: it only asserts `TimetablePeriod.Overlaps(...)` returns true; it does not assert rejection. |
| `TimetableSolutionValidator_ShouldUseHalfOpenTimeIntervals` | Actual overlap fails; `end == next start` does not. | Solution validator | **Partial.** `TimetableEntry_ShouldDetectRealClockOverlapAcrossShifts` tests the entry overlap predicate and adjacency boundary, not solution-level validation. |
| `TimetableSolutionValidator_ShouldRejectSectionOverlap` | Same section cannot have overlapping entries. | Solution validator | **No.** |
| `TimetableSolutionValidator_ShouldRejectTeacherOverlapAcrossShifts` | Same teacher cannot be scheduled in overlapping real clock times on the same day, regardless of shift name. | Solution validator | **No equivalent validator test.** Existing entry test checks only a time predicate, not teacher identity or two shifts. |
| `TeacherCapacity_ShouldBeIndependentlySetBySchoolPrincipal` | SchoolPrincipal can set and edit each teacher’s value independently; 3–36 are allowed, and 24–30 are suggested defaults only, not mandatory. No per-shift capacity is created. | Capacity authorization/value validation | **No.** |
| `TimetableSolutionValidator_ShouldEnforceSharedTeacherCapacity` | Configured capacity values 2 and 37 fail; capacities 3 and 36 are valid; 24–30 are suggested defaults, not a mandatory range. Total assigned sessions across all shifts, including supervisor sessions, must not exceed the configured capacity; no minimum teaching workload is implied. | Solution validator | **No.** |
| `TeacherCapacity_ShouldInterpretWeeklyTeachingHoursAsSessions` | Keep `Teacher.WeeklyTeachingHours` unchanged; interpret each value as 45-minute sessions/week, display «جلسه در هفته», and never convert to 60-minute hours. Validate minimum 3, suggested defaults 24–30 (not mandatory), maximum 36. | Capacity value/readiness validation | **No.** |
| `TimetableReadinessValidator_ShouldRejectTeacherCapacityOutside3To36Sessions` | Invalid `Teacher.WeeklyTeachingHours` values below 3 or above 36 produce a teacher-scoped readiness Error; values 3–36 are valid, with 24–30 suggested but not mandatory. | Readiness validator/report | **No.** |
| `TimetableReadinessValidator_ShouldDetectTeacherCapacityChangeSinceSnapshot` | A changed current `Teacher.WeeklyTeachingHours` is reported as a source-data change before Submit, Approve, or Publish; require revalidation against current capacity or a new version, without mutating the prior snapshot. | Readiness validator/workflow | **No.** |
| `TimetableCapacityReport_ShouldPreserveSnapshotAndAggregateAllShifts` | Report configured capacity, assigned sessions across all shifts, and remaining capacity; historical reports use the immutable snapshot value after current capacity changes. | Capacity report | **No.** |
| `TimetableSolutionValidator_ShouldEnforceFourFiveSixPeriodsEachDay` | Grades 1–3 have 4, 4–6 have 5, and 7–12 have 6 lessons on each day. | Solution validator | **No.** Existing snapshot boundary-total test checks weekly totals only. |
| `TimetableSolutionValidator_ShouldRequireAllSixDays` | A section with a missing school day fails even if total weekly count matches. | Solution validator | **No.** |
| `TimetableSolutionValidator_ShouldMatchActiveCurriculumSessionsExactly` | Every active GradeSubject gets exactly its approved weekly session count; inactive or extra-subject entries fail. No conversion to 60-minute hours occurs. | Solution validator | **No.** |
| `TimetableSolutionValidator_ShouldExcludeBreaksFromLessonCounts` | Breaks never count as lessons/capacity, and lesson overlap with a break fails. | Solution validator | **No equivalent solution-level test.** |
| `TimetableReadinessValidator_ShouldResolveOneSupervisorPerSection` | Grades 1–3 derive from primary assignment; grades 4–12 use exactly one valid TeacherAssignment-backed supervisor; reject missing, duplicate, or wrong-grade sources. | Readiness validator | **No.** `TimetableEntry_ShouldUsePrimarySourceForPrimaryGrades` only checks source IDs are mutually exclusive; it does not provide a grade or verify grade/source matching. |
| `TimetableReadinessValidator_ShouldRequireSupervisorPeriodOneAllSixDays` | Effective supervisor teaches period 1 on all six days; missing/wrong teacher fails. | Readiness / solution validators | **No.** |
| `TimetableSolutionValidator_ShouldCountSupervisorLessonOnce` | Period-one supervisor sessions count once toward curriculum sessions and teacher capacity. | Solution validator | **No.** |
| `TimetableSolutionValidator_ShouldRejectMismatchedEntryYearOrVersion` | A Version entry with a different year/version cannot validate against the owning Version and source Snapshot. | Solution validator | **No.** |
| `TimetableSnapshot_ShouldRejectClockDuplicatePeriods` | Different period IDs with duplicate or overlapping real times in the copied source period facts are rejected. | Snapshot | **No.** |
| `TimetableSolutionValidator_ShouldAcceptOnlyExactWeeklyTotals` | Version entries match exact weekly totals: grades 1–3 = 24, 4–6 = 30, 7–12 = 36. | Solution validator | **Partial.** Existing grade-boundary tests check totals through the old Snapshot contract, not Version entries validated against source-only Snapshot facts. |
| `TimetableSolutionValidator_ShouldRejectDuplicateSectionDayPeriod` | The Version cannot contain duplicate section/day/period entries. | Solution validator | **Partial.** Existing `TimetableSnapshot_ShouldRejectDuplicateSectionPeriodEntry` checks a duplicate through the old Snapshot contract, not Version-owned entries. |
| `OrToolsTimetableEngine_ShouldBuildThroughTimetableInputBuilder` | Engine receives immutable validated input through `TimetableInputBuilder` and uses Google OR-Tools CP-SAT. | Generator/engine | **No.** No engine or input-builder test was found. |
| `OrToolsTimetableEngine_ShouldEnforceHardConstraints` | CP-SAT output satisfies all curriculum, daily/weekly, capacity, real-time conflict, break, shift, source, and supervisor hard rules. | Engine and independent solution validator | **No.** |
| `OrToolsTimetableEngine_ShouldValidateEveryCandidateIndependently` | A CP-SAT candidate is independently validated before it is returned; invalid candidates are never publishable or labeled Infeasible. | Solution validator/workflow | **No.** |
| `OrToolsTimetableEngine_ShouldReturnAtMostThreeDistinctValidProposals` | Return up to three unique validated proposals; fewer available proposals are returned as-is, without padding or duplicates. | Engine/workflow | **No.** |
| `OrToolsTimetableEngine_ShouldKeepSoftPreferencesNonBlocking` | Day spread, teacher daily-load balance, and reduced idle gaps affect ranking only; a valid hard-constraint solution is not rejected for score. | Engine/solution validator | **No.** |
| `TimetableGenerationQuality_ShouldRemainSoftAndAllowConsecutiveSessions` | Distribution is soft; consecutive sessions do not invalidate a solution. | Quality result | **Yes.** `TimetableGenerationQuality_ShouldBeSoftAndAllowConsecutiveSessions` checks soft flags and consecutive allowance, but does not test teacher-load balance or idle-gap objective behavior. |
| `OrToolsTimetableEngine_ShouldMapAllSolverStatuses` | Optimal, Feasible, Infeasible, Unknown, ModelInvalid, and TimedOut are mapped distinctly; timeout never maps to Infeasible. | Engine/generation run | **No engine mapping test.** `TimetableGenerationRun_TimedOutMustNotBeInfeasible` checks run status storage only. |
| `OrToolsTimetableEngine_ShouldUseDefaultWorkerCountOne` | Default worker count is one; explicit supported configuration is passed to CP-SAT. | Engine configuration | **No.** |
| `OrToolsTimetableEngine_ShouldHonorTimeLimit` | Configured limit is applied; no incumbent at expiry maps to TimedOut, not Infeasible; a validated incumbent remains Feasible. | Engine/generation run | **No.** |
| `OrToolsTimetableEngine_ShouldStopOnCancellation` | Cancellation stops solving and marks lifecycle Cancelled, not TimedOut or Infeasible. | Engine/workflow | **No.** |
| `OrToolsTimetableEngine_ShouldRunOfflineOnWindowsAndLinux` | Packaged OR-Tools native/runtime assets load and solve without network access on both supported OS targets. | Deployment acceptance | **No.** |
| `OrToolsTimetableEngine_ShouldStayWithinLowMemoryBudget` | Default single-worker execution completes representative workloads under the supported 4 GB minimum-memory target. | Deployment acceptance | **No.** |
| `TimetableVersion_ShouldNotMutatePublishedOrArchivedEntries` | No edit path can change entries of a Published/Archived parent version. | Version aggregate | **Partial.** `PublishedAndArchivedEntry_ShouldBeImmutable` passes statuses into the entry; it does not test the current bypass where a caller supplies Draft for a published parent. |
| `TimetableVersion_ShouldAllowEditsOnlyInDraftOrGenerated` | Draft and Generated entries are editable; Submitted, Approved, Published, and Archived entries are not; Rejected must first return to Draft or be replaced by a new version. | Version aggregate | **No.** The existing entry test only covers Published/Archived statuses. |
| `TimetableVersion_ShouldFollowExactApprovalTransitions` | Enforce Draft → Generated → Submitted → Approved → Published → Archived, Submitted → Rejected → Draft, and the fingerprint-drift returns Submitted → Draft and Approved → Draft; require resubmission/reapproval and reject stale direct publication. | Version aggregate/workflow | **Partial.** `TimetableVersion_ShouldFollowApprovalAndPublicationLifecycle` was inspected, but it does not establish the corrected Generated/Submitted path, stale returns, or full transition matrix. |
| `TimetableVersion_SubmitForReviewRequiresSchoolPrincipal` | SchoolPrincipal submits a Generated version; EducationSupervisor cannot submit it. | Workflow authorization | **No.** |
| `TimetableVersion_ReviewRequiresEducationSupervisor` | Only EducationSupervisor approves/rejects Submitted versions; rejection requires a nonempty reason. | Workflow authorization/version | **No.** |
| `TimetableWorkflow_ShouldAuditVersionAndSettingsActions` | Audit records actor, action, UTC time, identities, result, and rejection reason for approved workflow/configuration operations. | Workflow/audit log | **No.** |
| `TimetablePublication_ShouldRollbackBothVersionsOnFailure` | Failure while archiving the previous publication leaves neither a partial new publication nor a partially archived old one. | Workflow/integration | **No.** No atomic workflow test was found. |
| `TimetableGenerationRun_UnknownCanCompleteRunningOnly` | Unknown completion is allowed only from Running. | Generation run | **Yes.** |
| `TimetableGenerationRun_CancelledAndFailedAreTerminal` | Cancelled and Failed cannot transition again. | Generation run | **Yes, representative transitions.** Full transition/state cross-product remains untested. |
| `TimetableGenerationRun_TimedOutMustNotBeInfeasible` | Timeout remains distinct from Infeasible. | Generation run | **Yes.** |

## G. Remaining architectural risks

1. **No implementation yet for the validators and workflow described above.** The inspected code currently enforces only a subset of these cross-entity invariants.
2. The existing `TimetableEntry.UpdateDraftSlot` accepts a caller-supplied version status. It must be replaced with immutable entries and version-owned draft replacement, or otherwise bound to the actual parent state.
3. Entry-level validation must operate on Version-owned Entries against source-only Snapshot facts. The existing implementation/test coverage does not yet establish all entry/version/year/source relationships, clock-time conflicts, daily counts, curriculum sessions, supervisor coverage, and shared teacher constraints at the solution-validation layer.
4. Existing break and clock-overlap tests exercise predicates, not rejection by a complete schedule validator.
5. Atomic publication cannot be guaranteed by entity methods alone. It requires a workflow transaction, concurrency protection, a unique published-version constraint, and an integration rollback test.
6. Composite FKs may require alternate keys on existing reference tables. Their exact feasibility must be confirmed during a later database-mapping phase without changing the existing domain ownership models.
7. A database guard is needed if immutable publication must also withstand direct SQL updates; filtered indexes and entity guards alone do not protect against out-of-band writes.
8. The approved solver dependency requires packaging the appropriate OR-Tools managed and native runtime assets for Windows and Linux. Offline installation and .NET 10 compatibility must be verified against the chosen package version.
9. A 4 GB minimum-memory target is a deployment constraint, not a guarantee from the domain model. Single-worker default, bounded time, realistic representative workloads, and OS-specific acceptance testing are required.
10. CP-SAT model construction and the independent validator must remain aligned. Any validator rejection of solver output must fail closed, be diagnosed as a model/engine defect, and must never be reclassified as Infeasible.

## H. Dependency-aware implementation sequence

1. Define immutable snapshot value objects and source capture rules; retain the six-day/45-minute constraints.
2. Complete settings aggregate validation for periods, breaks, and shift ownership.
3. Add year/school-aware section-shift and upper-grade supervisor validation while reusing existing assignment entities.
4. Make `TimetableEntry` immutable and route draft entry changes exclusively through `TimetableVersion`.
5. Implement `TimetableSnapshotValidator` for source-only snapshot identity, ownership, copied-source integrity, source fingerprint generation, and version/settings matching.
6. Implement `TimetableReadinessValidator` for source completeness, grade-to-assignment matching, section shift assignments, effective supervisors, capacity source readiness, and current-versus-snapshot fingerprint checks before Submit, Approve, and Publish.
7. Implement `TimetableSolutionValidator` for generated proposals and Version-owned entries against Snapshot source facts, including exact daily/weekly session totals, curriculum sessions, supervisor coverage, break exclusion, time conflicts, and shared capacity.
8. Implement `TimetableInputBuilder`, then `ITimetableGenerator` and its required `OrToolsTimetableEngine` CP-SAT implementation. Encode hard constraints separately from the day-spread, teacher-load-balance, and idle-gap soft objective.
9. Add solver configuration (WorkerCount default 1, configurable time limit, cancellation), distinct-proposal enumeration capped at three, and independent validation of every candidate.
10. Implement workflow operations for Active-year checks, authorization, generation-run lifecycle/status mapping, Snapshot/fingerprint-bound EducationSupervisor approvals, Submitted → Draft and Approved → Draft stale-source returns, mandatory resubmission/reapproval, audit of invalidated decisions, and atomic publish/archive transactions without adding a lifecycle status.
11. Add persistence mappings and constraints only in the separately authorized database phase; add workflow integration tests including rollback.
12. Add engine, solver mapping, Windows/Linux offline packaging, low-memory acceptance tests, and all other missing tests in the matrix before considering the corrected design complete.

## I. Snapshot History and Source Deactivation

### I.1. Immutable Snapshot History

Every captured TimetableSnapshot is an independent immutable historical record.

The following rules apply:

- Every Snapshot has a unique SnapshotId and belongs to exactly one TimetableVersion.
- Replacing a Version's current Snapshot changes only the Version's current Snapshot reference.
- The previous Snapshot must never be overwritten, mutated, or physically deleted as part of normal timetable operations.
- All previous Snapshots remain available for historical inspection and audit.
- Snapshot history must identify the owning Version, capture time, source fingerprint, and replacement context.
- The Version must retain an unambiguous reference to its current Snapshot.
- Approval records remain bound to the exact SnapshotId and SourceFingerprint reviewed by the EducationSupervisor. Replacing a Snapshot never changes an existing approval record.
- Historical Snapshot retention applies even when a Draft or Generated Version is revalidated and receives a replacement Snapshot.

Snapshot replacement is permitted only for Draft or Generated Versions, after successful readiness and applicable solution validation. If validation fails, the existing Snapshot remains the current Snapshot and no historical record is removed.

Published and Archived Versions, their Snapshots, Entries, and approval records remain immutable.

### I.2. Deactivation of Settings, Shifts, Periods, and Breaks

Deactivating or changing a source configuration must not mutate historical timetable data.

The following rules apply:

- Inactive settings cannot be selected for new timetable preparation or generation.
- Inactive shifts cannot receive new active section-shift assignments or be used in newly generated proposals.
- Inactive periods cannot be selected for new timetable Entries or generated proposals.
- Inactive breaks are excluded from current effective break configuration; any configuration change affecting the effective source data must be reflected in the source fingerprint.
- Existing Published and Archived Versions remain unchanged and historically readable, including their copied source names, times, active states, and other display facts.
- Source deactivation or modification must be detected by the current source fingerprint whenever it affects the normalized source facts used by timetable validation or generation.

Lifecycle handling after a relevant source change is:

| Version status | Required behavior |
|---|---|
| Draft | Revalidate against current sources. Replace the Snapshot only after successful validation; otherwise retain the existing Snapshot and require correction. |
| Generated | Revalidate all Entries against current sources. Replace the Snapshot only after successful validation; otherwise retain the existing Snapshot and require correction or regeneration. |
| Submitted | Return to Draft, stop the pending review, and require correction or regeneration and resubmission. |
| Approved | Return to Draft, invalidate the current approval, preserve the old approval in audit history, and require correction or regeneration, resubmission, and a new approval. |
| Published | Preserve the Version, Snapshot, Entries, and approval as immutable historical records. |
| Archived | Preserve the Version, Snapshot, Entries, and approval as immutable historical records. |

Deactivation must not silently delete assignments, Entries, Snapshots, or historical approvals. All relevant configuration changes and resulting stale-version transitions must be auditable.

A historical Published or Archived timetable is interpreted using its own immutable Snapshot, not by resolving its historical display data from the current active settings, shifts, periods, or breaks.
