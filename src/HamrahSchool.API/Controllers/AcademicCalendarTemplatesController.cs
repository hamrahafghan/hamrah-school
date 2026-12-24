using System.Security.Claims;
using HamrahSchool.API.Contracts.AcademicCalendarTemplates;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.API.Services;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/academic-calendar-templates")]
public class AcademicCalendarTemplatesController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly SchoolAccessService _schoolAccess;

    public AcademicCalendarTemplatesController(
        SchoolDbContext dbContext,
        SchoolAccessService schoolAccess)
    {
        _dbContext = dbContext;
        _schoolAccess = schoolAccess;
    }

    // دریافت تمام الگوهای تقویم
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AcademicCalendarTemplateResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var accessibleSchoolIds =
            await _schoolAccess.GetAccessibleSchoolIdsAsync(
                userId, cancellationToken);

        var templates = await _dbContext.AcademicCalendarTemplates
            .AsNoTracking()
            .Where(t => t.SchoolId == null ||
                        accessibleSchoolIds.Contains(t.SchoolId.Value))
            .OrderBy(t => t.ClimateZone)
            .ThenBy(t => t.SchoolId)
            .ThenByDescending(t => t.IsActive)
            .ThenBy(t => t.Name)
            .Select(t => new AcademicCalendarTemplateResponse(
                t.Id,
                t.SchoolId,
                t.Name,
                t.ClimateZone,
                t.TeachingEndOffset,
                t.OrdinaryExamStartOffset,
                t.OrdinaryExamEndOffset,
                t.ResultsEntryOffset,
                t.ResultsApprovalOffset,
                t.ConditionalExamStartOffset,
                t.ConditionalExamEndOffset,
                t.ClosureOffset,
                t.IsActive,
                t.CreatedAtUtc
            ))
            .ToListAsync(cancellationToken);

        return Ok(templates);
    }

    // دریافت یک الگوی مشخص
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AcademicCalendarTemplateResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var schoolId = await _dbContext.AcademicCalendarTemplates
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => t.SchoolId)
            .FirstOrDefaultAsync(cancellationToken);

        if (schoolId.HasValue &&
            !await _schoolAccess.CanViewAcademicCalendarAsync(
                schoolId.Value, userId, cancellationToken))
        {
            return Forbid();
        }

        var template = await _dbContext.AcademicCalendarTemplates
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new AcademicCalendarTemplateResponse(
                t.Id,
                t.SchoolId,
                t.Name,
                t.ClimateZone,
                t.TeachingEndOffset,
                t.OrdinaryExamStartOffset,
                t.OrdinaryExamEndOffset,
                t.ResultsEntryOffset,
                t.ResultsApprovalOffset,
                t.ConditionalExamStartOffset,
                t.ConditionalExamEndOffset,
                t.ClosureOffset,
                t.IsActive,
                t.CreatedAtUtc
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (template is null)
        {
            return NotFound(new
            {
                message = "الگوی تقویم موردنظر پیدا نشد."
            });
        }

        return Ok(template);
    }

    // ایجاد الگوی عمومی یا اختصاصی مکتب
    [HttpPost]
    public async Task<ActionResult<AcademicCalendarTemplateResponse>> Create(
        CreateAcademicCalendarTemplateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (request.SchoolId.HasValue)
        {
            if (!await _schoolAccess.CanManageAcademicCalendarAsync(
                    request.SchoolId.Value, userId, cancellationToken))
            {
                return Forbid();
            }
        }
        else if (!await _schoolAccess.CanManageGlobalAcademicCalendarAsync(userId))
        {
            return Forbid();
        }

        var validationError = ValidateDetails(
            request.Name,
            request.ClimateZone,
            request.TeachingEndOffset,
            request.OrdinaryExamStartOffset,
            request.OrdinaryExamEndOffset,
            request.ResultsEntryOffset,
            request.ResultsApprovalOffset,
            request.ConditionalExamStartOffset,
            request.ConditionalExamEndOffset,
            request.ClosureOffset);

        if (validationError is not null)
            return BadRequest(new { message = validationError });

        if (request.SchoolId.HasValue)
        {
            var schoolExists = await _dbContext.Schools
                .AnyAsync(
                    s => s.Id == request.SchoolId.Value,
                    cancellationToken);

            if (!schoolExists)
            {
                return NotFound(new
                {
                    message = "مکتب موردنظر پیدا نشد."
                });
            }
        }

        var activeTemplateExists = await _dbContext.AcademicCalendarTemplates
            .AnyAsync(
                t => t.SchoolId == request.SchoolId
                     && t.ClimateZone == request.ClimateZone
                     && t.IsActive,
                cancellationToken);

        if (activeTemplateExists)
        {
            return Conflict(new
            {
                message = request.SchoolId.HasValue
                    ? "برای این مکتب و منطقه، یک الگوی اختصاصی فعال وجود دارد."
                    : "برای این منطقه، یک الگوی عمومی فعال وجود دارد."
            });
        }

        AcademicCalendarTemplate template;

        try
        {
            template = new AcademicCalendarTemplate(
                request.Name,
                request.ClimateZone,
                request.TeachingEndOffset,
                request.OrdinaryExamStartOffset,
                request.OrdinaryExamEndOffset,
                request.ResultsEntryOffset,
                request.ResultsApprovalOffset,
                request.ConditionalExamStartOffset,
                request.ConditionalExamEndOffset,
                request.ClosureOffset,
                request.SchoolId);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new
            {
                message = exception.Message
            });
        }

        _dbContext.AcademicCalendarTemplates.Add(template);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                message = "ثبت الگو انجام نشد. احتمالاً یک الگوی فعال مشابه هم‌زمان ثبت شده است."
            });
        }

        var response = ToResponse(template);

        return CreatedAtAction(
            nameof(GetById),
            new { id = template.Id },
            response);
    }

    // ویرایش مشخصات الگو
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateAcademicCalendarTemplateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var template = await _dbContext.AcademicCalendarTemplates
            .FirstOrDefaultAsync(
                t => t.Id == id,
                cancellationToken);

        if (template is null)
        {
            return NotFound(new
            {
                message = "الگوی تقویم موردنظر پیدا نشد."
            });
        }

        if (!await CanManageTemplateAsync(template.SchoolId, userId, cancellationToken))
            return Forbid();

        var validationError = ValidateDetails(
            request.Name,
            request.ClimateZone,
            request.TeachingEndOffset,
            request.OrdinaryExamStartOffset,
            request.OrdinaryExamEndOffset,
            request.ResultsEntryOffset,
            request.ResultsApprovalOffset,
            request.ConditionalExamStartOffset,
            request.ConditionalExamEndOffset,
            request.ClosureOffset);

        if (validationError is not null)
            return BadRequest(new { message = validationError });

        if (template.IsActive)
        {
            var duplicateExists = await _dbContext.AcademicCalendarTemplates
                .AnyAsync(
                    t => t.Id != id
                         && t.SchoolId == template.SchoolId
                         && t.ClimateZone == request.ClimateZone
                         && t.IsActive,
                    cancellationToken);

            if (duplicateExists)
            {
                return Conflict(new
                {
                    message = "برای این محدوده، الگوی فعال دیگری وجود دارد."
                });
            }
        }

        try
        {
            template.UpdateDetails(
                request.Name,
                request.ClimateZone,
                request.TeachingEndOffset,
                request.OrdinaryExamStartOffset,
                request.OrdinaryExamEndOffset,
                request.ResultsEntryOffset,
                request.ResultsApprovalOffset,
                request.ConditionalExamStartOffset,
                request.ConditionalExamEndOffset,
                request.ClosureOffset);

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new
            {
                message = exception.Message
            });
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                message = "ویرایش الگو انجام نشد. احتمالاً محدودیت الگوهای فعال نقض شده است."
            });
        }

        return Ok(new
        {
            message = "الگوی تقویم با موفقیت ویرایش شد.",
            template = ToResponse(template)
        });
    }

    // فعال‌سازی الگو
    [HttpPatch("{id:guid}/activate")]
    public async Task<IActionResult> Activate(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var template = await _dbContext.AcademicCalendarTemplates
            .FirstOrDefaultAsync(
                t => t.Id == id,
                cancellationToken);

        if (template is null)
        {
            return NotFound(new
            {
                message = "الگوی تقویم موردنظر پیدا نشد."
            });
        }

        if (!await CanManageTemplateAsync(template.SchoolId, userId, cancellationToken))
            return Forbid();

        if (template.IsActive)
        {
            return Ok(new
            {
                message = "این الگو از قبل فعال است."
            });
        }

        if (template.SchoolId.HasValue)
        {
            var schoolExists = await _dbContext.Schools
                .AnyAsync(
                    s => s.Id == template.SchoolId.Value,
                    cancellationToken);

            if (!schoolExists)
            {
                return BadRequest(new
                {
                    message = "مکتب مربوط به این الگو وجود ندارد."
                });
            }
        }

        var otherActiveTemplates = await _dbContext.AcademicCalendarTemplates
            .Where(t =>
                t.Id != id &&
                t.SchoolId == template.SchoolId &&
                t.ClimateZone == template.ClimateZone &&
                t.IsActive)
            .ToListAsync(cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // الگوی فعال قبلی در همین محدوده غیرفعال می‌شود.
           foreach (var otherTemplate in otherActiveTemplates)
{
    otherTemplate.Deactivate();
}

// ابتدا غیرفعال‌سازی الگوی قبلی ثبت می‌شود.
await _dbContext.SaveChangesAsync(cancellationToken);

// سپس الگوی جدید فعال می‌شود.
template.Activate();

await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);

            return Conflict(new
            {
                message = "فعال‌سازی الگو انجام نشد. وضعیت الگوهای فعال را بررسی کنید."
            });
        }

        return Ok(new
        {
            message = "الگوی تقویم با موفقیت فعال شد.",
            template = ToResponse(template)
        });
    }

    // غیرفعال‌سازی الگو
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var template = await _dbContext.AcademicCalendarTemplates
            .FirstOrDefaultAsync(
                t => t.Id == id,
                cancellationToken);

        if (template is null)
        {
            return NotFound(new
            {
                message = "الگوی تقویم موردنظر پیدا نشد."
            });
        }

        if (!await CanManageTemplateAsync(template.SchoolId, userId, cancellationToken))
            return Forbid();

        if (!template.IsActive)
        {
            return Ok(new
            {
                message = "این الگو از قبل غیرفعال است."
            });
        }

        template.Deactivate();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "الگوی تقویم با موفقیت غیرفعال شد."
        });
    }

    // دریافت الگوی مؤثر برای یک مکتب
    // ابتدا الگوی اختصاصی و سپس الگوی عمومی بررسی می‌شود.
    [HttpGet("/api/schools/{schoolId:guid}/academic-calendar-template")]
    public async Task<ActionResult<AcademicCalendarTemplateResponse>> GetEffectiveTemplate(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (!await _schoolAccess.CanViewAcademicCalendarAsync(
                schoolId, userId, cancellationToken))
        {
            return Forbid();
        }

        var school = await _dbContext.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => new
            {
                s.Id,
                s.ClimateZone
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (school is null)
        {
            return NotFound(new
            {
                message = "مکتب موردنظر پیدا نشد."
            });
        }

        var template = await _dbContext.AcademicCalendarTemplates
            .AsNoTracking()
            .Where(t =>
                t.SchoolId == schoolId &&
                t.ClimateZone == school.ClimateZone &&
                t.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        if (template is null)
        {
            template = await _dbContext.AcademicCalendarTemplates
                .AsNoTracking()
                .Where(t =>
                    t.SchoolId == null &&
                    t.ClimateZone == school.ClimateZone &&
                    t.IsActive)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (template is null)
        {
            return NotFound(new
            {
                message = "برای منطقه تعلیمی این مکتب، الگوی تقویم فعالی ثبت نشده است."
            });
        }

        return Ok(ToResponse(template));
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        userId = Guid.Empty;

        if (User.Identity?.IsAuthenticated != true)
            return false;

        var userIdValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        return Guid.TryParse(userIdValue, out userId);
    }

    private Task<bool> CanManageTemplateAsync(
        Guid? schoolId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return schoolId.HasValue
            ? _schoolAccess.CanManageAcademicCalendarAsync(
                schoolId.Value, userId, cancellationToken)
            : _schoolAccess.CanManageGlobalAcademicCalendarAsync(userId);
    }

    // اعتبارسنجی مشترک مشخصات الگو
    private static string? ValidateDetails(
        string name,
        ClimateZone climateZone,
        int teachingEndOffset,
        int ordinaryExamStartOffset,
        int ordinaryExamEndOffset,
        int resultsEntryOffset,
        int resultsApprovalOffset,
        int conditionalExamStartOffset,
        int conditionalExamEndOffset,
        int closureOffset)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "نام الگوی تقویم الزامی است.";

        if (name.Trim().Length > 100)
            return "نام الگوی تقویم نمی‌تواند بیشتر از ۱۰۰ حرف باشد.";

        if (!Enum.IsDefined(climateZone))
            return "منطقه تعلیمی نامعتبر است.";

        var offsets = new[]
        {
            teachingEndOffset,
            ordinaryExamStartOffset,
            ordinaryExamEndOffset,
            resultsEntryOffset,
            resultsApprovalOffset,
            conditionalExamStartOffset,
            conditionalExamEndOffset,
            closureOffset
        };

        if (offsets.Any(offset => offset < 0))
            return "فاصله تاریخ‌ها در الگو نمی‌تواند منفی باشد.";

        if (ordinaryExamEndOffset < ordinaryExamStartOffset)
            return "پایان امتحان عادی نمی‌تواند قبل از شروع آن باشد.";

        if (conditionalExamEndOffset < conditionalExamStartOffset)
            return "پایان امتحان مشروط نمی‌تواند قبل از شروع آن باشد.";

        return null;
    }

    // تبدیل Entity به Response
    private static AcademicCalendarTemplateResponse ToResponse(
        AcademicCalendarTemplate template)
    {
        return new AcademicCalendarTemplateResponse(
            template.Id,
            template.SchoolId,
            template.Name,
            template.ClimateZone,
            template.TeachingEndOffset,
            template.OrdinaryExamStartOffset,
            template.OrdinaryExamEndOffset,
            template.ResultsEntryOffset,
            template.ResultsApprovalOffset,
            template.ConditionalExamStartOffset,
            template.ConditionalExamEndOffset,
            template.ClosureOffset,
            template.IsActive,
            template.CreatedAtUtc
        );
    }
}
