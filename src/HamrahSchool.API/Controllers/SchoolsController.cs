using HamrahSchool.API.Contracts.Schools;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools")]
public class SchoolsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;

    public SchoolsController(SchoolDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SchoolResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var schools = await _dbContext.Schools
            .AsNoTracking()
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