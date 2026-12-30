using System.Security.Claims;
using HamrahSchool.API.Contracts.Subjects;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public sealed class SubjectsController : ControllerBase
{
    private readonly CurriculumManagementService _service;
    private readonly ICurriculumPlanManagementService _plans;
    private readonly SchoolAccessService _schoolAccess;

    public SubjectsController(
        CurriculumManagementService service,
        ICurriculumPlanManagementService plans,
        SchoolAccessService schoolAccess)
    {
        _service = service;
        _plans = plans;
        _schoolAccess = schoolAccess;
    }

    // دریافت فهرست مضامین
    [HttpGet("subjects")]
    public async Task<ActionResult<IReadOnlyList<SubjectResponse>>> GetSubjects(
        CancellationToken cancellationToken)
    {
        var result = await _service.GetSubjectsAsync(cancellationToken);
        return Ok(result);
    }

    // ایجاد مضمون جدید
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPost("subjects")]
    public async Task<ActionResult<SubjectResponse>> CreateSubject(
        [FromBody] CreateSubjectRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateSubjectAsync(
                request.Code,
                request.Name,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // تغییر نام مضمون
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPut("subjects/{subjectId:guid}")]
    public async Task<ActionResult<SubjectResponse>> RenameSubject(
        Guid subjectId,
        [FromBody] UpdateSubjectRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.RenameSubjectAsync(
                subjectId,
                request.Name,
                cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // غیرفعال‌سازی مضمون؛ حذف فزیکی انجام نمی‌شود
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPatch("subjects/{subjectId:guid}/deactivate")]
    public async Task<IActionResult> DeactivateSubject(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _service.DeactivateSubjectAsync(
                subjectId,
                cancellationToken);

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    // دریافت فهرست نصاب‌های درسی
    [HttpGet("curricula")]
    public async Task<ActionResult<IReadOnlyList<CurriculumPlanResponse>>>
        GetCurricula(CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (actorId is null)
            return Unauthorized();

        var schoolIds = await _schoolAccess.GetAccessibleSchoolIdsAsync(
            actorId.Value, cancellationToken);
        var result = await _service.GetCurriculaAsync(
            schoolIds, cancellationToken);
        return Ok(result);
    }

    // The unscoped legacy route cannot safely choose a School or AcademicYear.
    [HttpPost("curricula")]
    public IActionResult CreateCurriculum(
        [FromBody] CreateCurriculumPlanRequest request,
        CancellationToken cancellationToken)
        => Conflict(new
        {
            message = "ایجاد Plan باید از مسیر مدرسه و سال تعلیمی مشخص انجام شود."
        });

    // Direct activation bypasses Submit, review authorization and audit reasons.
    [HttpPost("curricula/{curriculumId:guid}/activate")]
    public IActionResult ActivateCurriculum(
        Guid curriculumId,
        CancellationToken cancellationToken)
        => Conflict(new
        {
            message = "تأیید مستقیم حذف شده است؛ Plan باید Submit و توسط EducationSupervisor بررسی شود."
        });

    // دریافت خلاصه ساعات و اعتبار نصاب برای صنف‌های ۱ تا ۱۲
    [HttpGet("curricula/{curriculumId:guid}/summary")]
    public async Task<IActionResult> GetCurriculumSummary(
            Guid curriculumId,
            CancellationToken cancellationToken)
    {
        var authorization = await EnsurePlanViewAccessAsync(
            curriculumId, cancellationToken);
        if (authorization is not null)
            return authorization;

        try
        {
            var result = await _service.GetCurriculumSummaryAsync(
                curriculumId,
                cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    // دریافت مضامین و ساعات هفتگی یک صنف در یک نصاب
    [HttpGet("curricula/{curriculumId:guid}/grades/{gradeNumber:int}/subjects")]
    public async Task<IActionResult> GetGradeSubjects(
            Guid curriculumId,
            int gradeNumber,
            CancellationToken cancellationToken)
    {
        var authorization = await EnsurePlanViewAccessAsync(
            curriculumId, cancellationToken);
        if (authorization is not null)
            return authorization;

        try
        {
            var result = await _service.GetGradeSubjectsAsync(
                curriculumId,
                gradeNumber,
                cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // Mutations use the reason-bearing, school-scoped workflow routes.
    [HttpPut("curricula/{curriculumId:guid}/grades/{gradeNumber:int}/subjects")]
    public IActionResult SetGradeSubject(
        Guid curriculumId,
        int gradeNumber,
        [FromBody] UpdateGradeSubjectRequest request,
        CancellationToken cancellationToken)
        => Conflict(new
        {
            message = "برای ثبت تغییر دارای علت، از مسیر مدیریت CurriculumPlan استفاده کنید."
        });

    [HttpPatch("curricula/{curriculumId:guid}/grades/{gradeNumber:int}/subjects/{subjectId:guid}/deactivate")]
    public IActionResult DeactivateGradeSubject(
        Guid curriculumId,
        int gradeNumber,
        Guid subjectId,
        CancellationToken cancellationToken)
        => Conflict(new
        {
            message = "برای ثبت تغییر دارای علت، از مسیر مدیریت CurriculumPlan استفاده کنید."
        });

    private async Task<IActionResult?> EnsurePlanViewAccessAsync(
        Guid curriculumId,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (actorId is null)
            return Unauthorized();

        var plan = await _plans.GetPlanAsync(curriculumId, cancellationToken);
        if (plan?.SchoolId is not Guid schoolId ||
            plan.AcademicYearId is null)
        {
            return NotFound(new { message = "نصاب موردنظر پیدا نشد." });
        }

        return await _schoolAccess.CanAccessSchoolAsync(
            schoolId, actorId.Value, cancellationToken)
            ? null
            : Forbid();
    }

    private Guid? GetActorId()
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(rawId, out var actorId) && actorId != Guid.Empty
            ? actorId
            : null;
    }
}
