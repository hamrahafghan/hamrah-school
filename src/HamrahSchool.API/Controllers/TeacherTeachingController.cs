using System.Security.Claims;
using HamrahSchool.API.Contracts.TeacherTeaching;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/teacher-teaching")]
public sealed class TeacherTeachingController : ControllerBase
{
    private readonly TeacherTeachingService _service;
    private readonly SchoolAccessService _schoolAccess;

    public TeacherTeachingController(
        TeacherTeachingService service,
        SchoolAccessService schoolAccess)
    {
        _service = service;
        _schoolAccess = schoolAccess;
    }

    [HttpGet("teachers/{teacherId:guid}/specialties")]
    public async Task<IActionResult> GetSpecialties(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.GetSpecialtiesAsync(
                schoolId, teacherId, cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpPost("teachers/{teacherId:guid}/specialties")]
    public async Task<IActionResult> AddSpecialty(
        Guid schoolId,
        Guid teacherId,
        [FromBody] CreateTeacherSubjectSpecialtyRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.AddSpecialtyAsync(
                schoolId, teacherId, request, cancellationToken);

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

    [HttpDelete("teachers/{teacherId:guid}/specialties/{specialtyId:guid}")]
    public async Task<IActionResult> DeactivateSpecialty(
        Guid schoolId,
        Guid teacherId,
        Guid specialtyId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.DeactivateSpecialtyAsync(
                schoolId, teacherId, specialtyId, cancellationToken);

            return result
                ? NoContent()
                : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("academic-years/{academicYearId:guid}/assignments")]
    public async Task<IActionResult> GetAssignments(
        Guid schoolId,
        Guid academicYearId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, false, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.GetAssignmentsAsync(
                schoolId, academicYearId, cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpPost("teachers/{teacherId:guid}/assignments")]
    public async Task<IActionResult> CreateAssignment(
        Guid schoolId,
        Guid teacherId,
        [FromBody] CreateTeacherAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.CreateAssignmentAsync(
                schoolId, teacherId, request, cancellationToken);

            return CreatedAtAction(
                nameof(GetAssignments),
                new
                {
                    schoolId,
                    academicYearId = request.AcademicYearId
                },
                result);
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

    [HttpPost("teachers/{teacherId:guid}/primary-classroom-assignments")]
    public async Task<IActionResult> CreatePrimaryClassroomAssignments(
        Guid schoolId,
        Guid teacherId,
        [FromBody] CreatePrimaryClassroomAssignmentsRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result =
                await _service.CreatePrimaryClassroomAssignmentsAsync(
                    schoolId, teacherId, request, cancellationToken);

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

    [HttpDelete("academic-years/{academicYearId:guid}/sections/{classSectionId:guid}/primary-classroom-assignments")]
    public async Task<IActionResult> DeactivatePrimaryClassroomAssignments(
        Guid schoolId,
        Guid academicYearId,
        Guid classSectionId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result =
                await _service.DeactivatePrimaryClassroomAssignmentsAsync(
                    schoolId, academicYearId, classSectionId, cancellationToken);

            return result ? NoContent() : NotFound();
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

    [HttpDelete("academic-years/{academicYearId:guid}/assignments/{assignmentId:guid}")]
    public async Task<IActionResult> DeactivateAssignment(
        Guid schoolId,
        Guid academicYearId,
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, true, cancellationToken))
            return Forbid();

        try
        {
            var result = await _service.DeactivateAssignmentAsync(
                schoolId, academicYearId, assignmentId, cancellationToken);

            return result ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    private async Task<bool> HasAccessAsync(
        Guid schoolId,
        bool manage,
        CancellationToken cancellationToken)
    {
        var userIdValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId))
            return false;

        return manage
            ? await _schoolAccess.CanManageTeachersAsync(
                schoolId, userId, cancellationToken)
            : await _schoolAccess.CanViewTeachersAsync(
                schoolId, userId, cancellationToken);
    }
}
