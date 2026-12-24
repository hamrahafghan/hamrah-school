using System.Security.Claims;
using HamrahSchool.API.Contracts.Teachers;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/teachers")]
public class TeachersController : ControllerBase
{
    private readonly TeacherService _teacherService;
    private readonly SchoolAccessService _schoolAccess;

    public TeachersController(
        TeacherService teacherService,
        SchoolAccessService schoolAccess)
    {
        _teacherService = teacherService;
        _schoolAccess = schoolAccess;
    }

    private async Task<bool> HasTeacherAccessAsync(
        Guid schoolId,
        bool manage,
        CancellationToken cancellationToken)
    {
        var userIdValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId))
            return false;

        return manage
            ? await _schoolAccess.CanManageTeachersAsync(
                schoolId, userId, cancellationToken)
            : await _schoolAccess.CanViewTeachersAsync(
                schoolId, userId, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TeacherResponse>> Update(
        Guid schoolId,
        Guid id,
        [FromBody] UpdateTeacherRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var teacher = await _teacherService.UpdateAsync(
                schoolId,
                id,
                request,
                cancellationToken);

            if (teacher == null)
                return NotFound(new { message = "استاد موردنظر پیدا نشد." });

            return Ok(teacher);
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

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<TeacherResponse>> Deactivate(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        var teacher = await _teacherService.DeactivateAsync(
            schoolId,
            id,
            cancellationToken);

        if (teacher == null)
            return NotFound(new { message = "استاد موردنظر پیدا نشد." });

        return Ok(teacher);
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<TeacherResponse>> Activate(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        var teacher = await _teacherService.ActivateAsync(
            schoolId,
            id,
            cancellationToken);

        if (teacher == null)
            return NotFound(new { message = "استاد موردنظر پیدا نشد." });

        return Ok(teacher);
    }

    [HttpPost]
    public async Task<ActionResult<TeacherResponse>> Create(
        Guid schoolId,
        [FromBody] CreateTeacherRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var teacher = await _teacherService.CreateAsync(
                schoolId,
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { schoolId, id = teacher.Id },
                teacher);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<ActionResult<TeacherListResponse>> GetList(
        Guid schoolId,
        [FromQuery] string? search,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!await HasTeacherAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        try
        {
            var result = await _teacherService.GetListAsync(
                schoolId,
                search,
                isActive,
                page,
                pageSize,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TeacherResponse>> GetById(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        var teacher = await _teacherService.GetByIdAsync(
            schoolId,
            id,
            cancellationToken);

        if (teacher == null)
        {
            return NotFound(new
            {
                message = "استاد موردنظر در این مکتب پیدا نشد."
            });
        }

        return Ok(teacher);
    }
}
