using System.Security.Claims;
using HamrahSchool.API.Contracts.TeacherEducations;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/teachers/{teacherId:guid}/educations")]
public class TeacherEducationsController : ControllerBase
{
    private readonly TeacherEducationService _service;
    private readonly SchoolAccessService _schoolAccess;

    public TeacherEducationsController(
        TeacherEducationService service,
        SchoolAccessService schoolAccess)
    {
        _service = service;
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

    [HttpPost]
    public async Task<ActionResult<TeacherEducationResponse>> Create(
        Guid schoolId,
        Guid teacherId,
        [FromBody] CreateTeacherEducationRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var education = await _service.CreateAsync(
                schoolId,
                teacherId,
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    schoolId,
                    teacherId,
                    educationId = education.Id
                },
                education);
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

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TeacherEducationResponse>>> GetList(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.GetListAsync(
                schoolId,
                teacherId,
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

    [HttpGet("{educationId:guid}")]
    public async Task<ActionResult<TeacherEducationResponse>> GetById(
        Guid schoolId,
        Guid teacherId,
        Guid educationId,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        var education = await _service.GetByIdAsync(
            schoolId,
            teacherId,
            educationId,
            cancellationToken);

        if (education == null)
        {
            return NotFound(new
            {
                message = "سابقه تحصیلی موردنظر پیدا نشد."
            });
        }

        return Ok(education);
    }

    [HttpPut("{educationId:guid}")]
    public async Task<ActionResult<TeacherEducationResponse>> Update(
        Guid schoolId,
        Guid teacherId,
        Guid educationId,
        [FromBody] UpdateTeacherEducationRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasTeacherAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var education = await _service.UpdateAsync(
                schoolId,
                teacherId,
                educationId,
                request,
                cancellationToken);

            if (education == null)
            {
                return NotFound(new
                {
                    message = "استاد یا سابقه تحصیلی موردنظر پیدا نشد."
                });
            }

            return Ok(education);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
