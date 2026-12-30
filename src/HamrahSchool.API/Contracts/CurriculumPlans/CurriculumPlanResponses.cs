using HamrahSchool.Core.Enums;

namespace HamrahSchool.API.Contracts.CurriculumPlans;

public sealed record CurriculumPlanVersionResponse(
    Guid Id,
    Guid SchoolId,
    Guid AcademicYearId,
    int VersionNumber,
    CurriculumPlanStatus Status,
    Guid? PreviousVersionPlanId,
    Guid? CopiedFromPlanId,
    Guid? SupersededByPlanId,
    string Name,
    string EffectiveFromAcademicYear,
    DateTime CreatedAtUtc,
    DateTime? SubmittedAtUtc,
    DateTime? ApprovedAtUtc,
    DateTime? RejectedAtUtc,
    DateTime? SupersededAtUtc);

public sealed record CurriculumPlanDetailsResponse(
    CurriculumPlanVersionResponse Plan,
    IReadOnlyList<CurriculumPlanGradeSubjectResponse> GradeSubjects);

public sealed record CurriculumPlanGradeSubjectResponse(
    Guid Id,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int GradeNumber,
    int WeeklyHours,
    bool IsActive);

public sealed record CurriculumPlanAuditEventResponse(
    Guid Id,
    Guid PlanId,
    Guid SchoolId,
    Guid AcademicYearId,
    int VersionNumber,
    CurriculumPlanAuditEventType EventType,
    CurriculumPlanStatus? FromStatus,
    CurriculumPlanStatus ToStatus,
    Guid ActorId,
    DateTime OccurredAtUtc,
    string Reason,
    Guid CorrelationId,
    string? BeforeHash,
    string? AfterHash,
    string? ChangeSetJson);
