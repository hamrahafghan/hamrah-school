using System.Security.Claims;
using HamrahSchool.API.Contracts.Schools;
using HamrahSchool.API.Services;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools")]
public class SchoolsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly SchoolAccessService _schoolAccess;

    public SchoolsController(
        SchoolDbContext dbContext,
        SchoolAccessService schoolAccess)
    {
        _dbContext = dbContext;
        _schoolAccess = schoolAccess;
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var value =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SchoolResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        var accessibleSchoolIds =
            await _schoolAccess.GetAccessibleSchoolIdsAsync(
                userId,
                cancellationToken);

        var schools = await _dbContext.Schools
            .AsNoTracking()
            .Where(s => accessibleSchoolIds.Contains(s.Id))
            .OrderBy(s => s.Name)
            .Select(s => new SchoolResponse(
                s.Id,
                s.Name,
                s.ClimateZone,
                s.CreatedAtUtc,
                s.IsActive
            ))
            .ToListAsync(cancellationToken);

        return Ok(schools);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SchoolResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        var canAccess = await _schoolAccess.CanAccessSchoolAsync(
            id,
            userId,
            cancellationToken);

        if (!canAccess)
            return Forbid();

        var school = await _dbContext.Schools
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SchoolResponse(
                s.Id,
                s.Name,
                s.ClimateZone,
                s.CreatedAtUtc,
                s.IsActive
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (school is null)
            return NotFound(new
            {
                message = "مکتب موردنظر پیدا نشد."
            });

        return Ok(school);
    }

    [Authorize(Roles = RoleNames.SystemAdmin)]
    [HttpPost]
    public async Task<ActionResult<SchoolResponse>> Create(
        CreateSchoolRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "نام مکتب الزامی است."
            });
        }

        if (request.Name.Trim().Length > 200)
        {
            return BadRequest(new
            {
                message = "نام مکتب نمی‌تواند بیشتر از ۲۰۰ حرف باشد."
            });
        }

        if (!Enum.IsDefined(request.ClimateZone))
        {
            return BadRequest(new
            {
                message = "منطقه تعلیمی نامعتبر است."
            });
        }

        var school = new School(
            request.Name,
            request.ClimateZone);

        _dbContext.Schools.Add(school);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var response = new SchoolResponse(
            school.Id,
            school.Name,
            school.ClimateZone,
            school.CreatedAtUtc,
            school.IsActive
        );

        return CreatedAtAction(
            nameof(GetById),
            new { id = school.Id },
            response
        );
    }
}
