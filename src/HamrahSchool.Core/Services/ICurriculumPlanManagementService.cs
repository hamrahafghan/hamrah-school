using HamrahSchool.Core.Entities;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Services;

public interface ICurriculumPlanManagementService
{
    Task<IReadOnlyList<CurriculumPlan>> GetPlansAsync(
        IReadOnlyCollection<Guid> schoolIds,
        Guid? academicYearId,
        CancellationToken cancellationToken);

    Task<CurriculumPlan?> GetPlanAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CurriculumPlan>> GetVersionHistoryAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CurriculumPlanAuditEvent>> GetAuditEventsAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CurriculumPlanGradeSubject>> GetGradeSubjectsAsync(
        Guid planId,
        int? gradeNumber,
        CancellationToken cancellationToken);

    Task<CurriculumPlan> CreateDraftAsync(
        Guid schoolId,
        Guid academicYearId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task<CurriculumPlan> CreateRevisionAsync(
        Guid sourcePlanId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task<CurriculumPlan> CopyToAcademicYearAsync(
        Guid sourcePlanId,
        Guid targetAcademicYearId,
        string? name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task<CurriculumPlan> UpdateDraftAsync(
        Guid planId,
        string name,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task<CurriculumPlanGradeSubject> SetGradeSubjectAsync(
        Guid planId,
        int gradeNumber,
        Guid subjectId,
        int weeklyHours,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task DeleteGradeSubjectAsync(
        Guid planId,
        Guid gradeSubjectId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task SubmitAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task ApproveAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);

    Task RejectAsync(
        Guid planId,
        CurriculumPlanTransitionContext context,
        CancellationToken cancellationToken);
}
