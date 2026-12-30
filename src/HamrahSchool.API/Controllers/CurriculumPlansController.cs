using System.Security.Claims;
using HamrahSchool.API.Contracts.CurriculumPlans;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Services;
using HamrahSchool.Core.ValueObjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public sealed class CurriculumPlansController : ControllerBase
{
    private readonly ICurriculumPlanManagementService _plans;
    private readonly SchoolAccessService _schoolAccess;

    public CurriculumPlansController(
        ICurriculumPlanManagementService plans,
        SchoolAccessService schoolAccess)
    {
        _plans = plans;
        _schoolAccess = schoolAccess;
    }

    [HttpGet("schools/{schoolId:guid}/academic-years/{academicYearId:guid}/curriculum-plans")]
    public async Task<IActionResult> List(
        Guid schoolId,
        Guid academicYearId,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        if (!await _schoolAccess.CanAccessSchoolAsync(
                schoolId, actorId, cancellationToken))
        {
            return Forbid();
        }

        var plans = await _plans.GetPlansAsync(
            [schoolId], academicYearId, cancellationToken);
        return Ok(plans.Select(ToVersionResponse));
    }

    [HttpGet("curriculum-plans/{planId:guid}")]
    public async Task<IActionResult> Get(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var (plan, error) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.View, cancellationToken);
        if (error is not null)
            return error;

        var gradeSubjects = await _plans.GetGradeSubjectsAsync(
            planId, null, cancellationToken);
        return Ok(new CurriculumPlanDetailsResponse(
            ToVersionResponse(plan!),
            gradeSubjects.Select(ToGradeSubjectResponse).ToList()));
    }

    [HttpGet("curriculum-plans/{planId:guid}/versions")]
    public async Task<IActionResult> GetVersions(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var (plan, error) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.View, cancellationToken);
        if (error is not null)
            return error;

        var versions = await _plans.GetVersionHistoryAsync(
            plan!.Id, cancellationToken);
        return Ok(versions.Select(ToVersionResponse));
    }

    [HttpGet("curriculum-plans/{planId:guid}/audit-events")]
    public async Task<IActionResult> GetAuditEvents(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var (_, error) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.View, cancellationToken);
        if (error is not null)
            return error;

        var events = await _plans.GetAuditEventsAsync(
            planId, cancellationToken);
        return Ok(events.Select(ToAuditResponse));
    }

    [HttpGet("curriculum-plans/{planId:guid}/grades/{gradeNumber:int}/subjects")]
    public async Task<IActionResult> GetGradeSubjects(
        Guid planId,
        int gradeNumber,
        CancellationToken cancellationToken)
    {
        var (_, error) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.View, cancellationToken);
        if (error is not null)
            return error;

        if (gradeNumber is < 1 or > 12)
            return BadRequest(new { message = "شماره صنف باید بین ۱ تا ۱۲ باشد." });

        var entries = await _plans.GetGradeSubjectsAsync(
            planId, gradeNumber, cancellationToken);
        return Ok(entries.Select(ToGradeSubjectResponse));
    }

    [HttpPost("schools/{schoolId:guid}/academic-years/{academicYearId:guid}/curriculum-plans")]
    public async Task<IActionResult> Create(
        Guid schoolId,
        Guid academicYearId,
        [FromBody] CreateCurriculumPlanRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        if (!await _schoolAccess.CanManageCurriculumPlansAsync(
                schoolId, actorId, cancellationToken))
        {
            return Forbid();
        }

        var (context, error) = CreateContext(request.Reason, actorId);
        if (error is not null)
            return error;

        return await ExecuteMutationAsync(async () =>
        {
            var plan = await _plans.CreateDraftAsync(
                schoolId, academicYearId, request.Name, context!, cancellationToken);
            return CreatedAtAction(
                nameof(Get),
                new { planId = plan.Id },
                ToVersionResponse(plan));
        });
    }

    [HttpPost("curriculum-plans/{planId:guid}/revisions")]
    public async Task<IActionResult> CreateRevision(
        Guid planId,
        [FromBody] ReviseCurriculumPlanRequest request,
        CancellationToken cancellationToken)
    {
        var (source, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            var revision = await _plans.CreateRevisionAsync(
                source!.Id, request.Name, context!, cancellationToken);
            return CreatedAtAction(
                nameof(Get),
                new { planId = revision.Id },
                ToVersionResponse(revision));
        });
    }

    [HttpPost("curriculum-plans/{sourcePlanId:guid}/copy-to/{targetAcademicYearId:guid}")]
    public async Task<IActionResult> CopyToAcademicYear(
        Guid sourcePlanId,
        Guid targetAcademicYearId,
        [FromBody] CopyCurriculumPlanRequest request,
        CancellationToken cancellationToken)
    {
        var (source, accessError) = await GetAuthorizedPlanAsync(
            sourcePlanId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            var copy = await _plans.CopyToAcademicYearAsync(
                source!.Id,
                targetAcademicYearId,
                request.Name,
                context!,
                cancellationToken);
            return CreatedAtAction(
                nameof(Get),
                new { planId = copy.Id },
                ToVersionResponse(copy));
        });
    }

    [HttpPut("curriculum-plans/{planId:guid}")]
    public async Task<IActionResult> UpdateDraft(
        Guid planId,
        [FromBody] UpdateCurriculumPlanRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            var updated = await _plans.UpdateDraftAsync(
                plan!.Id, request.Name, context!, cancellationToken);
            return Ok(ToVersionResponse(updated));
        });
    }

    [HttpPut("curriculum-plans/{planId:guid}/grades/{gradeNumber:int}/subjects")]
    public async Task<IActionResult> SetGradeSubject(
        Guid planId,
        int gradeNumber,
        [FromBody] SetCurriculumPlanGradeSubjectRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            var entry = await _plans.SetGradeSubjectAsync(
                plan!.Id,
                gradeNumber,
                request.SubjectId,
                request.WeeklyHours,
                context!,
                cancellationToken);
            return Ok(ToGradeSubjectResponse(entry));
        });
    }

    [HttpDelete("curriculum-plans/{planId:guid}/grade-subjects/{gradeSubjectId:guid}")]
    public async Task<IActionResult> DeleteGradeSubject(
        Guid planId,
        Guid gradeSubjectId,
        [FromBody] CurriculumPlanTransitionRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            await _plans.DeleteGradeSubjectAsync(
                plan!.Id,
                gradeSubjectId,
                context!,
                cancellationToken);
            return NoContent();
        });
    }

    [HttpPost("curriculum-plans/{planId:guid}/submit")]
    public async Task<IActionResult> Submit(
        Guid planId,
        [FromBody] CurriculumPlanTransitionRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Manage, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            await _plans.SubmitAsync(plan!.Id, context!, cancellationToken);
            return NoContent();
        });
    }

    [HttpPost("curriculum-plans/{planId:guid}/approve")]
    public async Task<IActionResult> Approve(
        Guid planId,
        [FromBody] CurriculumPlanTransitionRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Review, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            await _plans.ApproveAsync(plan!.Id, context!, cancellationToken);
            return NoContent();
        });
    }

    [HttpPost("curriculum-plans/{planId:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid planId,
        [FromBody] CurriculumPlanTransitionRequest request,
        CancellationToken cancellationToken)
    {
        var (plan, accessError) = await GetAuthorizedPlanAsync(
            planId, PlanAccess.Review, cancellationToken);
        if (accessError is not null)
            return accessError;

        if (!TryGetActorId(out var actorId))
            return Unauthorized();

        var (context, contextError) = CreateContext(request.Reason, actorId);
        if (contextError is not null)
            return contextError;

        return await ExecuteMutationAsync(async () =>
        {
            await _plans.RejectAsync(plan!.Id, context!, cancellationToken);
            return NoContent();
        });
    }

    private async Task<(CurriculumPlan? Plan, IActionResult? Error)>
        GetAuthorizedPlanAsync(
            Guid planId,
            PlanAccess access,
            CancellationToken cancellationToken)
    {
        if (!TryGetActorId(out var actorId))
            return (null, Unauthorized());

        var plan = await _plans.GetPlanAsync(planId, cancellationToken);
        if (plan is null ||
            plan.SchoolId is not Guid schoolId ||
            plan.AcademicYearId is null)
        {
            return (null, NotFound(new { message = "نصاب موردنظر پیدا نشد." }));
        }

        var permitted = access switch
        {
            PlanAccess.View => await _schoolAccess.CanAccessSchoolAsync(
                schoolId, actorId, cancellationToken),
            PlanAccess.Manage => await _schoolAccess.CanManageCurriculumPlansAsync(
                schoolId, actorId, cancellationToken),
            PlanAccess.Review => await _schoolAccess.CanReviewCurriculumPlansAsync(
                schoolId, actorId, cancellationToken),
            _ => false
        };

        return permitted
            ? (plan, null)
            : (null, Forbid());
    }

    private (CurriculumPlanTransitionContext? Context, IActionResult? Error)
        CreateContext(string? reason, Guid actorId)
    {
        var correlationId = Guid.NewGuid();
        if (Request.Headers.TryGetValue("X-Correlation-ID", out var rawCorrelationId))
        {
            if (!Guid.TryParse(rawCorrelationId.ToString(), out correlationId) ||
                correlationId == Guid.Empty)
            {
                return (null, BadRequest(new
                {
                    message = "X-Correlation-ID باید یک Guid معتبر باشد."
                }));
            }
        }

        try
        {
            return (
                new CurriculumPlanTransitionContext(
                    actorId,
                    DateTime.UtcNow,
                    reason ?? string.Empty,
                    correlationId),
                null);
        }
        catch (ArgumentException exception)
        {
            return (null, BadRequest(new { message = exception.Message }));
        }
    }

    private async Task<IActionResult> ExecuteMutationAsync(
        Func<Task<IActionResult>> mutation)
    {
        try
        {
            return await mutation();
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new { message = exception.Message });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                message = "تغییر به‌دلیل تعارض داده یا محدودیت پایگاه داده انجام نشد."
            });
        }
    }

    private bool TryGetActorId(out Guid actorId)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdValue, out actorId) && actorId != Guid.Empty;
    }

    private static CurriculumPlanVersionResponse ToVersionResponse(
        CurriculumPlan plan)
        => new(
            plan.Id,
            plan.SchoolId!.Value,
            plan.AcademicYearId!.Value,
            plan.VersionNumber!.Value,
            plan.Status,
            plan.PreviousVersionPlanId,
            plan.CopiedFromPlanId,
            plan.SupersededByPlanId,
            plan.Name,
            plan.EffectiveFromAcademicYear,
            plan.CreatedAtUtc,
            plan.SubmittedAtUtc,
            plan.ApprovedAtUtc,
            plan.RejectedAtUtc,
            plan.SupersededAtUtc);

    private static CurriculumPlanGradeSubjectResponse ToGradeSubjectResponse(
        CurriculumPlanGradeSubject entry)
        => new(
            entry.Id,
            entry.SubjectId,
            entry.SubjectCode,
            entry.SubjectName,
            entry.GradeNumber,
            entry.WeeklyHours,
            entry.IsActive);

    private static CurriculumPlanAuditEventResponse ToAuditResponse(
        CurriculumPlanAuditEvent audit)
        => new(
            audit.Id,
            audit.PlanId,
            audit.SchoolId,
            audit.AcademicYearId,
            audit.VersionNumber,
            audit.EventType,
            audit.FromStatus,
            audit.ToStatus,
            audit.ActorId,
            audit.OccurredAtUtc,
            audit.Reason,
            audit.CorrelationId,
            audit.BeforeHash,
            audit.AfterHash,
            audit.ChangeSetJson);

    private enum PlanAccess
    {
        View,
        Manage,
        Review
    }
}
