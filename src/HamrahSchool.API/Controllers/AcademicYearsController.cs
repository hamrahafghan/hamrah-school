using System.Security.Claims;
using HamrahSchool.API.Contracts.AcademicYears;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/academic-years")]
public class AcademicYearsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly CurriculumManagementService _curriculumService;
    private readonly SchoolAccessService _schoolAccessService;

    public AcademicYearsController(
        SchoolDbContext dbContext,
        CurriculumManagementService curriculumService,
        SchoolAccessService schoolAccessService)
    {
        _dbContext = dbContext;
        _curriculumService = curriculumService;
        _schoolAccessService = schoolAccessService;
    }

    // دریافت فهرست سال‌های تعلیمی یک مکتب
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AcademicYearResponse>>> GetAll(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: false, cancellationToken))
            return Forbid();

        var schoolExists = await _dbContext.Schools
            .AnyAsync(s => s.Id == schoolId, cancellationToken);

        if (!schoolExists)
        {
            return NotFound(new
            {
                message = "مکتب موردنظر پیدا نشد."
            });
        }

        var academicYears = await _dbContext.AcademicYears
            .AsNoTracking()
            .Where(a => a.SchoolId == schoolId)
            .OrderByDescending(a => a.StartDate)
            .Select(a => new AcademicYearResponse(
                a.Id,
                a.SchoolId,
                a.Name,
                a.StartDate,
                a.EndDate,
                a.CreatedAtUtc,
                a.IsActive
            ))
            .ToListAsync(cancellationToken);

        return Ok(academicYears);
    }

    // دریافت جزئیات یک سال تعلیمی
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AcademicYearResponse>> GetById(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: false, cancellationToken))
            return Forbid();

        var academicYear = await _dbContext.AcademicYears
            .AsNoTracking()
            .Where(a => a.Id == id && a.SchoolId == schoolId)
            .Select(a => new AcademicYearResponse(
                a.Id,
                a.SchoolId,
                a.Name,
                a.StartDate,
                a.EndDate,
                a.CreatedAtUtc,
                a.IsActive
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (academicYear is null)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر در این مکتب پیدا نشد."
            });
        }

        return Ok(academicYear);
    }

// دریافت تاریخچه تغییر وضعیت یک سال تعلیمی
[HttpGet("{id:guid}/history")]
public async Task<ActionResult<IReadOnlyList<AcademicYearStatusHistoryResponse>>>
    GetHistory(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
{
    if (!await HasAccessAsync(schoolId, manage: false, cancellationToken))
        return Forbid();

    var academicYearExists = await _dbContext.AcademicYears
        .AnyAsync(
            a => a.Id == id && a.SchoolId == schoolId,
            cancellationToken);

    if (!academicYearExists)
    {
        return NotFound(new
        {
            message = "سال تعلیمی موردنظر در این مکتب پیدا نشد."
        });
    }

    var history = await _dbContext.AcademicYearStatusHistories
        .AsNoTracking()
        .Where(h => h.AcademicYearId == id)
        .OrderByDescending(h => h.ChangedAtUtc)
        .Select(h => new AcademicYearStatusHistoryResponse(
            h.Id,
            h.AcademicYearId,
            h.PreviousStatus,
            h.NewStatus,
            h.ChangedAtUtc,
            h.Reason,
            h.ChangedByUserId
        ))
        .ToListAsync(cancellationToken);

    return Ok(history);
}
    // ایجاد سال تعلیمی جدید
    [HttpPost]
    public async Task<ActionResult<AcademicYearResponse>> Create(
        Guid schoolId,
        CreateAcademicYearRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        var schoolExists = await _dbContext.Schools
            .AnyAsync(s => s.Id == schoolId, cancellationToken);

        if (!schoolExists)
        {
            return NotFound(new
            {
                message = "مکتب موردنظر پیدا نشد."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "نام سال تعلیمی الزامی است."
            });
        }

        var name = request.Name.Trim();

        if (name.Length > 50)
        {
            return BadRequest(new
            {
                message = "نام سال تعلیمی نمی‌تواند بیشتر از ۵۰ حرف باشد."
            });
        }

        if (request.StartDate == default || request.EndDate == default)
        {
            return BadRequest(new
            {
                message = "تاریخ شروع و پایان سال تعلیمی الزامی است."
            });
        }

        if (request.EndDate <= request.StartDate)
        {
            return BadRequest(new
            {
                message = "تاریخ پایان باید بعد از تاریخ شروع باشد."
            });
        }

        var nameExists = await _dbContext.AcademicYears
            .AnyAsync(
                a => a.SchoolId == schoolId && a.Name == name,
                cancellationToken);

        if (nameExists)
        {
            return Conflict(new
            {
                message = "این نام سال تعلیمی قبلاً در این مکتب ثبت شده است."
            });
        }

        var overlapExists = await _dbContext.AcademicYears
            .AnyAsync(
                a => a.SchoolId == schoolId
                     && a.StartDate <= request.EndDate
                     && a.ClosureDate >= request.StartDate,
                cancellationToken);

        if (overlapExists)
        {
            return Conflict(new
            {
                message = "بازه زمانی این سال تعلیمی با یک سال تعلیمی دیگر تداخل دارد."
            });
        }

        var academicYear = new AcademicYear(
            schoolId,
            name,
            request.StartDate,
            request.EndDate);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            _dbContext.AcademicYears.Add(academicYear);
            await _dbContext.SaveChangesAsync(cancellationToken);

            // ایجاد خودکار پیش‌نویس مستقل نصاب برای سال تعلیمی جدید
            await _curriculumService.CreateDraftForAcademicYearAsync(
                name,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new { message = exception.Message });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new
            {
                message = "ثبت سال تعلیمی یا ایجاد پیش‌نویس نصاب انجام نشد."
            });
        }

        var response = new AcademicYearResponse(
            academicYear.Id,
            academicYear.SchoolId,
            academicYear.Name,
            academicYear.StartDate,
            academicYear.EndDate,
            academicYear.CreatedAtUtc,
            academicYear.IsActive);

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                schoolId,
                id = academicYear.Id
            },
            response);
    }

    // تغییر تاریخ‌های سال تعلیمی
    [HttpPut("{id:guid}/dates")]
    public async Task<IActionResult> UpdateDates(
        Guid schoolId,
        Guid id,
        UpdateAcademicYearDatesRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        var academicYear = await FindAcademicYearAsync(
            schoolId,
            id,
            cancellationToken);

        if (academicYear is null)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر پیدا نشد."
            });
        }

        if (request.StartDate == default || request.EndDate == default)
        {
            return BadRequest(new
            {
                message = "تاریخ شروع و پایان الزامی است."
            });
        }

        if (request.EndDate <= request.StartDate)
        {
            return BadRequest(new
            {
                message = "تاریخ پایان باید بعد از تاریخ شروع باشد."
            });
        }

        var overlapExists = await _dbContext.AcademicYears
            .AnyAsync(
                a => a.SchoolId == schoolId
                     && a.Id != id
                     && a.StartDate <= request.EndDate
                     && a.ClosureDate >= request.StartDate,
                cancellationToken);

        if (overlapExists)
        {
            return Conflict(new
            {
                message = "تاریخ‌های انتخاب‌شده با بازه یک سال تعلیمی دیگر تداخل دارند."
            });
        }

        try
        {
            academicYear.ChangeDates(
                request.StartDate,
                request.EndDate);

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new
            {
                message = exception.Message
            });
        }

        return Ok(new
        {
            message = "تاریخ‌های سال تعلیمی با موفقیت تغییر کرد."
        });
    }

    // فعال‌سازی سال تعلیمی
    // در هر مکتب فقط یک سال فعال مجاز است.
    [HttpPatch("{id:guid}/activate")]
    public async Task<IActionResult> Activate(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        var academicYear = await FindAcademicYearAsync(
            schoolId,
            id,
            cancellationToken);

        if (academicYear is null)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر پیدا نشد."
            });
        }

        if (academicYear.Status == AcademicYearStatus.Active)
        {
            return Ok(new
            {
                message = "این سال تعلیمی از قبل فعال است."
            });
        }

        var otherActiveYears = await _dbContext.AcademicYears
            .Where(a =>
                a.SchoolId == schoolId &&
                a.Id != id &&
                a.Status == AcademicYearStatus.Active)
            .ToListAsync(cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // ابتدا سال فعال قبلی جایگزین می‌شود.
            foreach (var otherYear in otherActiveYears)
            {
                var previousStatus = otherYear.Status;

                otherYear.Supersede();

                _dbContext.AcademicYearStatusHistories.Add(
                    new AcademicYearStatusHistory(
                        otherYear.Id,
                        previousStatus,
                        otherYear.Status,
                        $"با فعال‌سازی سال تعلیمی {academicYear.Name} جایگزین شد."));
            }

            // ذخیره وضعیت سال قبلی قبل از فعال‌سازی سال جدید
            await _dbContext.SaveChangesAsync(cancellationToken);

            // فعال‌سازی سال انتخاب‌شده
            var selectedPreviousStatus = academicYear.Status;

            academicYear.Activate();

            _dbContext.AcademicYearStatusHistories.Add(
                new AcademicYearStatusHistory(
                    academicYear.Id,
                    selectedPreviousStatus,
                    academicYear.Status,
                    "فعال‌سازی سال تعلیمی توسط مدیر مکتب."));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync(cancellationToken);

            return BadRequest(new
            {
                message = exception.Message
            });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);

            return Conflict(new
            {
                message = "فعال‌سازی سال تعلیمی انجام نشد. احتمالاً وضعیت سال‌ها هم‌زمان تغییر کرده است."
            });
        }

        return Ok(new
        {
            message = "سال تعلیمی با موفقیت فعال شد و سال فعال قبلی به‌عنوان جایگزین‌شده ثبت گردید."
        });
    }

    // بستن سال تعلیمی
    [HttpPatch("{id:guid}/close")]
    public async Task<IActionResult> Close(
        Guid schoolId,
        Guid id,
        ChangeAcademicYearStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        return await ChangeStatusAsync(
            schoolId,
            id,
            request,
            AcademicYearStatus.Closed,
            cancellationToken);
    }

    // مسیر سازگاری با API قدیمی
    // این مسیر اکنون همان عملیات بستن سال را انجام می‌دهد.
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid schoolId,
        Guid id,
        ChangeAcademicYearStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        return await ChangeStatusAsync(
            schoolId,
            id,
            request,
            AcademicYearStatus.Closed,
            cancellationToken);
    }

    // بازگشایی سال تعلیمی بسته‌شده
    [HttpPatch("{id:guid}/reopen")]
    public async Task<IActionResult> Reopen(
        Guid schoolId,
        Guid id,
        ChangeAcademicYearStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(schoolId, manage: true, cancellationToken))
            return Forbid();

        return await ChangeStatusAsync(
            schoolId,
            id,
            request,
            AcademicYearStatus.Active,
            cancellationToken);
    }

    // انجام تغییر وضعیت همراه با ثبت تاریخچه
    private async Task<IActionResult> ChangeStatusAsync(
        Guid schoolId,
        Guid id,
        ChangeAcademicYearStatusRequest request,
        AcademicYearStatus targetStatus,
        CancellationToken cancellationToken)
    {
        var academicYear = await FindAcademicYearAsync(
            schoolId,
            id,
            cancellationToken);

        if (academicYear is null)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر پیدا نشد."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "دلیل تغییر وضعیت الزامی است."
            });
        }

        if (request.Reason.Trim().Length > 500)
        {
            return BadRequest(new
            {
                message = "دلیل تغییر وضعیت نمی‌تواند بیشتر از ۵۰۰ حرف باشد."
            });
        }

        // اگر وضعیت از قبل همان وضعیت باشد، تاریخچه تکراری ثبت نمی‌شود.
        if (academicYear.Status == targetStatus)
        {
            return BadRequest(new
            {
                message = "سال تعلیمی از قبل در همین وضعیت قرار دارد."
            });
        }

        // فقط وضعیت‌های مجاز در این عملیات پذیرفته می‌شوند.
        if (targetStatus == AcademicYearStatus.Closed &&
            academicYear.Status != AcademicYearStatus.Active)
        {
            return BadRequest(new
            {
                message = "فقط سال تعلیمی فعال قابل بسته‌شدن است."
            });
        }

        if (targetStatus == AcademicYearStatus.Active &&
            academicYear.Status != AcademicYearStatus.Closed)
        {
            return BadRequest(new
            {
                message = "فقط سال تعلیمی بسته‌شده از این مسیر قابل بازگشایی است."
            });
        }

        // بازگشایی نیز نباید باعث فعال‌بودن دو سال در یک مکتب شود.
               if (targetStatus == AcademicYearStatus.Active)
        {
            var anotherActiveYearExists = await _dbContext.AcademicYears
                .AnyAsync(
                    a => a.SchoolId == schoolId &&
                         a.Status == AcademicYearStatus.Active &&
                         a.Id != academicYear.Id,
                    cancellationToken);

            if (anotherActiveYearExists)
            {
                return Conflict(new
                {
                    message = "برای بازگشایی این سال، ابتدا باید سال تعلیمی فعال دیگر بسته یا جایگزین شود."
                });
            }
        }

        var previousStatus = academicYear.Status;

        try
        {
            if (targetStatus == AcademicYearStatus.Closed)
            {
                academicYear.Close();
            }
            else if (targetStatus == AcademicYearStatus.Active)
            {
                academicYear.Reopen();
            }

            var history = new AcademicYearStatusHistory(
                academicYear.Id,
                previousStatus,
                targetStatus,
                request.Reason.Trim());

            _dbContext.AcademicYearStatusHistories.Add(history);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                message = targetStatus == AcademicYearStatus.Closed
                    ? "سال تعلیمی با موفقیت بسته شد."
                    : "سال تعلیمی با موفقیت بازگشایی شد.",
                academicYear.Id,
                academicYear.Name,
                academicYear.Status,
                academicYear.IsActive
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                message = "تغییر وضعیت سال تعلیمی انجام نشد. لطفاً وضعیت فعلی سال‌ها را بررسی کنید."
            });
        }
    }

    private async Task<bool> HasAccessAsync(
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
            ? await _schoolAccessService.CanManageAcademicYearsAsync(
                schoolId, userId, cancellationToken)
            : await _schoolAccessService.CanViewAcademicYearsAsync(
                schoolId, userId, cancellationToken);
    }
    // جستجوی سال تعلیمی متعلق به مکتب مشخص
private async Task<AcademicYear?> FindAcademicYearAsync(
    Guid schoolId,
    Guid id,
    CancellationToken cancellationToken)
{
    return await _dbContext.AcademicYears
        .FirstOrDefaultAsync(
            a => a.Id == id && a.SchoolId == schoolId,
            cancellationToken);
}
}
