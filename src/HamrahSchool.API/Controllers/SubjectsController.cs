using HamrahSchool.API.Contracts.Subjects;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public sealed class SubjectsController : ControllerBase
{
    private readonly CurriculumManagementService _service;

    public SubjectsController(CurriculumManagementService service)
    {
        _service = service;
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
        var result = await _service.GetCurriculaAsync(cancellationToken);
        return Ok(result);
    }

    // ایجاد نصاب درسی جدید
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPost("curricula")]
    public async Task<ActionResult<CurriculumPlanResponse>> CreateCurriculum(
        [FromBody] CreateCurriculumPlanRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateCurriculumAsync(
                request.Name,
                request.EffectiveFromAcademicYear,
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

    // فعال‌سازی نصاب و غیرفعال‌سازی نصاب فعال قبلی
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPost("curricula/{curriculumId:guid}/activate")]
    public async Task<IActionResult> ActivateCurriculum(
        Guid curriculumId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _service.ActivateCurriculumAsync(
                curriculumId,
                cancellationToken);

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // دریافت خلاصه ساعات و اعتبار نصاب برای صنف‌های ۱ تا ۱۲
    [HttpGet("curricula/{curriculumId:guid}/summary")]
    public async Task<ActionResult<IReadOnlyList<GradeCurriculumSummaryResponse>>>
        GetCurriculumSummary(
            Guid curriculumId,
            CancellationToken cancellationToken)
    {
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
    public async Task<ActionResult<IReadOnlyList<GradeSubjectResponse>>>
        GetGradeSubjects(
            Guid curriculumId,
            int gradeNumber,
            CancellationToken cancellationToken)
    {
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

    // افزودن مضمون به صنف یا تغییر ساعات هفتگی آن
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPut("curricula/{curriculumId:guid}/grades/{gradeNumber:int}/subjects")]
    public async Task<ActionResult<GradeSubjectResponse>> SetGradeSubject(
        Guid curriculumId,
        int gradeNumber,
        [FromBody] UpdateGradeSubjectRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.SetGradeSubjectAsync(
                curriculumId,
                gradeNumber,
                request.SubjectId,
                request.WeeklyHours,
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
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // غیرفعال‌سازی یک مضمون در یک صنف؛ سابقه آن حفظ می‌شود
    [Authorize(Policy = "SystemAdminOnly")]
    [HttpPatch("curricula/{curriculumId:guid}/grades/{gradeNumber:int}/subjects/{subjectId:guid}/deactivate")]
    public async Task<IActionResult> DeactivateGradeSubject(
        Guid curriculumId,
        int gradeNumber,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _service.DeactivateGradeSubjectAsync(
                curriculumId,
                gradeNumber,
                subjectId,
                cancellationToken);

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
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
}
