using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.ValueObjects;

public sealed record CurriculumPlanAuditEvent(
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
    string? BeforeHash = null,
    string? AfterHash = null,
    string? ChangeSetJson = null);
