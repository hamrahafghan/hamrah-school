using System.Security.Claims;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/academic-years/{academicYearId:guid}/sections/{classSectionId:guid}/mark-sheets")]
public class SubjectMarkSheetsController : ControllerBase
{
    private readonly SubjectMarkSheetService _service;
    private readonly SubjectMarkSheetAccessService _access;

    public SubjectMarkSheetsController(
        SubjectMarkSheetService service,
        SubjectMarkSheetAccessService access)
    {
        _service = service;
        _access = access;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        Guid academicYearId,
        Guid classSectionId,
        [FromBody] CreateSubjectMarkSheetRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (!await _access.CanCreateAsync(
                userId,
                academicYearId,
                classSectionId,
                request.GradeSubjectId,
                request.TeacherId,
                cancellationToken))
        {
            return Forbid();
        }

        try
        {
            var markSheet = await _service.CreateAsync(
                academicYearId,
                classSectionId,
                request.GradeSubjectId,
                request.TeacherId,
                request.Period,
                request.WrittenMax,
                request.OralMax,
                request.ClassActivityMax,
                request.HomeworkMax,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    academicYearId,
                    classSectionId,
                    markSheetId = markSheet.Id
                },
                ToResponse(markSheet));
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

    [HttpGet("{markSheetId:guid}")]
    public async Task<IActionResult> GetById(
        Guid academicYearId,
        Guid classSectionId,
        Guid markSheetId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var markSheet = await _service.GetByIdAsync(
            markSheetId,
            cancellationToken);

        if (markSheet == null ||
            markSheet.AcademicYearId != academicYearId ||
            markSheet.ClassSectionId != classSectionId)
        {
            return NotFound(new { message = "شقه موردنظر پیدا نشد." });
        }

        if (!await _access.CanViewAsync(userId, markSheet, cancellationToken))
            return Forbid();

        return Ok(ToResponse(markSheet));
    }

    [HttpGet("{markSheetId:guid}/entries")]
    public async Task<IActionResult> GetEntries(
        Guid academicYearId,
        Guid classSectionId,
        Guid markSheetId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var markSheet = await _service.GetByIdAsync(
            markSheetId,
            cancellationToken);

        if (markSheet == null ||
            markSheet.AcademicYearId != academicYearId ||
            markSheet.ClassSectionId != classSectionId)
        {
            return NotFound(new { message = "شقه موردنظر پیدا نشد." });
        }

        if (!await _access.CanViewAsync(userId, markSheet, cancellationToken))
            return Forbid();

        var entries = await _service.GetEntriesAsync(
            markSheetId,
            cancellationToken);

        return Ok(entries.Select(e => new SubjectMarkSheetEntryResponse(
            e.Id,
            e.StudentEnrollmentId,
            e.WrittenMark,
            e.OralMark,
            e.ClassActivityMark,
            e.HomeworkMark,
            e.GetTotalMark()
        )));
    }

    [HttpPut("{markSheetId:guid}/entries/{entryId:guid}")]
    public async Task<IActionResult> UpdateEntryMarks(
        Guid academicYearId,
        Guid classSectionId,
        Guid markSheetId,
        Guid entryId,
        [FromBody] UpdateSubjectMarkSheetEntryRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var markSheet = await _service.GetByIdAsync(
            markSheetId,
            cancellationToken);

        if (markSheet == null ||
            markSheet.AcademicYearId != academicYearId ||
            markSheet.ClassSectionId != classSectionId)
        {
            return NotFound(new { message = "شقه موردنظر پیدا نشد." });
        }

        if (!await _access.CanEditAsync(userId, markSheet, cancellationToken))
            return Forbid();

        try
        {
            var entry = await _service.UpdateEntryMarksAsync(
                markSheetId,
                entryId,
                request.WrittenMark,
                request.OralMark,
                request.ClassActivityMark,
                request.HomeworkMark,
                cancellationToken);

            return Ok(new SubjectMarkSheetEntryResponse(
                entry.Id,
                entry.StudentEnrollmentId,
                entry.WrittenMark,
                entry.OralMark,
                entry.ClassActivityMark,
                entry.HomeworkMark,
                entry.GetTotalMark()
            ));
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

    private bool TryGetCurrentUserId(out Guid userId)
    {
        userId = Guid.Empty;

        if (User.Identity?.IsAuthenticated != true)
            return false;

        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    private static SubjectMarkSheetResponse ToResponse(SubjectMarkSheet markSheet)
    {
        return new SubjectMarkSheetResponse(
            markSheet.Id,
            markSheet.AcademicYearId,
            markSheet.ClassSectionId,
            markSheet.GradeSubjectId,
            markSheet.TeacherId,
            markSheet.Period,
            markSheet.WrittenMax,
            markSheet.OralMax,
            markSheet.ClassActivityMax,
            markSheet.HomeworkMax,
            markSheet.GetTotalMaximum(),
            markSheet.CreatedAtUtc
        );
    }
}

public sealed record CreateSubjectMarkSheetRequest(
    Guid GradeSubjectId,
    Guid TeacherId,
    MarkSheetPeriod Period,
    int WrittenMax,
    int OralMax,
    int ClassActivityMax,
    int HomeworkMax
);

public sealed record UpdateSubjectMarkSheetEntryRequest(
    int WrittenMark,
    int OralMark,
    int ClassActivityMark,
    int HomeworkMark
);

public sealed record SubjectMarkSheetResponse(
    Guid Id,
    Guid AcademicYearId,
    Guid ClassSectionId,
    Guid GradeSubjectId,
    Guid TeacherId,
    MarkSheetPeriod Period,
    int WrittenMax,
    int OralMax,
    int ClassActivityMax,
    int HomeworkMax,
    int TotalMaximum,
    DateTime CreatedAtUtc
);

public sealed record SubjectMarkSheetEntryResponse(
    Guid Id,
    Guid StudentEnrollmentId,
    int WrittenMark,
    int OralMark,
    int ClassActivityMark,
    int HomeworkMark,
    int TotalMark
);
