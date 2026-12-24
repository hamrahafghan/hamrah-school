using HamrahSchool.API.Contracts.ClassSections;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.API.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[Authorize]
[ApiController]
[Route("api/schools/{schoolId:guid}/academic-years/{academicYearId:guid}/sections")]
public class SectionsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly SchoolAccessService _accessService;

    public SectionsController(
        SchoolDbContext dbContext,
        SchoolAccessService accessService)
    {
        _dbContext = dbContext;
        _accessService = accessService;
    }

    private async Task<bool> HasSectionAccessAsync(
        Guid schoolId,
        bool manage,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdValue, out var userId))
            return false;

        return manage
            ? await _accessService.CanManageSectionsAsync(
                schoolId, userId, cancellationToken)
            : await _accessService.CanViewSectionsAsync(
                schoolId, userId, cancellationToken);
    }

    // دریافت فهرست صنف‌های تعریف‌شده برای انتخاب در مدیریت بخش‌ها
    [HttpGet("/api/schools/{schoolId:guid}/grades")]
    public async Task<ActionResult<IReadOnlyList<GradeOptionResponse>>> GetGrades(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, false, cancellationToken))
            return Forbid();

        var grades = await _dbContext.Grades
            .AsNoTracking()
            .OrderBy(g => g.GradeNumber)
            .Select(g => new GradeOptionResponse(
                g.Id,
                g.GradeNumber,
                g.Name))
            .ToListAsync(cancellationToken);

        return Ok(grades);
    }

    // دریافت فهرست بخش‌های یک سال تعلیمی
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClassSectionResponse>>> GetAll(
        Guid schoolId,
        Guid academicYearId,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, false, cancellationToken))
            return Forbid();

        var academicYearExists = await _dbContext.AcademicYears
            .AnyAsync(
                a => a.Id == academicYearId
                     && a.SchoolId == schoolId,
                cancellationToken
            );

        if (!academicYearExists)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر در این مکتب پیدا نشد."
            });
        }

        var sections = await (
            from section in _dbContext.ClassSections.AsNoTracking()

            join grade in _dbContext.Grades.AsNoTracking()
                on section.GradeId equals grade.Id

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on section.AcademicYearId equals academicYear.Id

            where section.AcademicYearId == academicYearId
                  && academicYear.SchoolId == schoolId

            orderby grade.GradeNumber, section.Name

            select new ClassSectionResponse(
                section.Id,
                academicYear.Id,
                academicYear.Name,
                grade.Id,
                grade.GradeNumber,
                grade.Name,
                section.Name,
                section.CreatedAtUtc,
                section.IsActive
            )
        ).ToListAsync(cancellationToken);

        return Ok(sections);
    }

    // دریافت جزئیات یک بخش
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClassSectionResponse>> GetById(
        Guid schoolId,
        Guid academicYearId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, false, cancellationToken))
            return Forbid();

        var section = await (
            from c in _dbContext.ClassSections.AsNoTracking()

            join grade in _dbContext.Grades.AsNoTracking()
                on c.GradeId equals grade.Id

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on c.AcademicYearId equals academicYear.Id

            where c.Id == id
                  && c.AcademicYearId == academicYearId
                  && academicYear.SchoolId == schoolId

            select new ClassSectionResponse(
                c.Id,
                academicYear.Id,
                academicYear.Name,
                grade.Id,
                grade.GradeNumber,
                grade.Name,
                c.Name,
                c.CreatedAtUtc,
                c.IsActive
            )
        ).FirstOrDefaultAsync(cancellationToken);

        if (section is null)
        {
            return NotFound(new
            {
                message = "بخش صنفی موردنظر پیدا نشد."
            });
        }

        return Ok(section);
    }

    // ایجاد بخش جدید
    [HttpPost]
    public async Task<ActionResult<ClassSectionResponse>> Create(
        Guid schoolId,
        Guid academicYearId,
        CreateClassSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, true, cancellationToken))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "نام بخش الزامی است."
            });
        }

        var sectionName = request.Name.Trim();

        if (sectionName.Length > 50)
        {
            return BadRequest(new
            {
                message = "نام بخش نمی‌تواند بیشتر از ۵۰ حرف باشد."
            });
        }

        if (request.GradeId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "انتخاب صنف الزامی است."
            });
        }

        // بررسی مکتب و سال تعلیمی
        var academicYear = await _dbContext.AcademicYears
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.Id == academicYearId
                     && a.SchoolId == schoolId,
                cancellationToken
            );

        if (academicYear is null)
        {
            return NotFound(new
            {
                message = "سال تعلیمی موردنظر در این مکتب پیدا نشد."
            });
        }

        if (!academicYear.IsActive)
        {
            return BadRequest(new
            {
                message = "برای سال تعلیمی غیرفعال نمی‌توان بخش جدید ایجاد کرد."
            });
        }

        // بررسی صنف
        var grade = await _dbContext.Grades
            .AsNoTracking()
            .FirstOrDefaultAsync(
                g => g.Id == request.GradeId,
                cancellationToken
            );

        if (grade is null)
        {
            return BadRequest(new
            {
                message = "صنف انتخاب‌شده معتبر نیست."
            });
        }

        // جلوگیری از ایجاد نام تکراری در همان صنف و سال تعلیمی
        var sectionExists = await _dbContext.ClassSections
            .AnyAsync(
                c => c.AcademicYearId == academicYearId
                     && c.GradeId == request.GradeId
                     && c.Name == sectionName,
                cancellationToken
            );

        if (sectionExists)
        {
            return Conflict(new
            {
                message = "این بخش قبلاً برای صنف و سال تعلیمی انتخاب‌شده ثبت شده است."
            });
        }

        var section = new ClassSection(
            academicYearId,
            request.GradeId,
            sectionName
        );

        _dbContext.ClassSections.Add(section);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var response = new ClassSectionResponse(
            section.Id,
            academicYear.Id,
            academicYear.Name,
            grade.Id,
            grade.GradeNumber,
            grade.Name,
            section.Name,
            section.CreatedAtUtc,
            section.IsActive
        );

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                schoolId,
                academicYearId,
                id = section.Id
            },
            response
        );
    }

    // ویرایش نام بخش صنفی
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid schoolId,
        Guid academicYearId,
        Guid id,
        UpdateClassSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, true, cancellationToken))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "نام بخش الزامی است."
            });
        }

        var sectionName = request.Name.Trim();

        if (sectionName.Length > 50)
        {
            return BadRequest(new
            {
                message = "نام بخش نمی‌تواند بیشتر از ۵۰ حرف باشد."
            });
        }

        var section = await FindSectionAsync(
            schoolId,
            academicYearId,
            id,
            cancellationToken
        );

        if (section is null)
        {
            return NotFound(new
            {
                message = "بخش صنفی موردنظر پیدا نشد."
            });
        }

        var duplicateExists = await _dbContext.ClassSections
            .AnyAsync(
                c => c.Id != id
                     && c.AcademicYearId == academicYearId
                     && c.GradeId == section.GradeId
                     && c.Name == sectionName,
                cancellationToken
            );

        if (duplicateExists)
        {
            return Conflict(new
            {
                message = "این نام قبلاً برای بخش دیگری از همین صنف در این سال تعلیمی ثبت شده است."
            });
        }

        section.Rename(sectionName);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "نام بخش صنفی با موفقیت ویرایش شد."
        });
    }

    // فعال‌سازی بخش
    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(
        Guid schoolId,
        Guid academicYearId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, true, cancellationToken))
            return Forbid();

        var section = await FindSectionAsync(
            schoolId,
            academicYearId,
            id,
            cancellationToken
        );

        if (section is null)
        {
            return NotFound(new
            {
                message = "بخش صنفی موردنظر پیدا نشد."
            });
        }

        section.Activate();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "بخش صنفی با موفقیت فعال شد."
        });
    }

    // غیرفعال‌سازی بخش
    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid schoolId,
        Guid academicYearId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasSectionAccessAsync(
                schoolId, true, cancellationToken))
            return Forbid();

        var section = await FindSectionAsync(
            schoolId,
            academicYearId,
            id,
            cancellationToken
        );

        if (section is null)
        {
            return NotFound(new
            {
                message = "بخش صنفی موردنظر پیدا نشد."
            });
        }

        section.Deactivate();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            message = "بخش صنفی با موفقیت غیرفعال شد."
        });
    }

    // پیدا کردن بخش با بررسی تعلق آن به مکتب و سال تعلیمی
    private async Task<ClassSection?> FindSectionAsync(
        Guid schoolId,
        Guid academicYearId,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        return await (
            from section in _dbContext.ClassSections

            join academicYear in _dbContext.AcademicYears
                on section.AcademicYearId equals academicYear.Id

            where section.Id == sectionId
                  && section.AcademicYearId == academicYearId
                  && academicYear.SchoolId == schoolId

            select section
        ).FirstOrDefaultAsync(cancellationToken);
    }
}