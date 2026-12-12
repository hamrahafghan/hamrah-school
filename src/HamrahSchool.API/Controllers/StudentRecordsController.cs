using HamrahSchool.API.Contracts.Students;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/students")]
public class StudentRecordsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;

    public StudentRecordsController(SchoolDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // دریافت کارت سوانح و تمام تاریخچه تحصیلی شاگرد
    [HttpGet("{studentId:guid}/record")]
    public async Task<ActionResult<StudentRecordResponse>> GetRecord(
        Guid studentId,
        CancellationToken cancellationToken)
    {
        // دریافت مشخصات شاگرد
        var student = await _dbContext.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.Id == studentId,
                cancellationToken
            );

        if (student is null)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر پیدا نشد."
            });
        }

        // دریافت تمام ثبت‌نام‌های شاگرد در مکاتب مختلف
        var enrollments = await (
            from enrollment in _dbContext.StudentEnrollments.AsNoTracking()

            join section in _dbContext.ClassSections.AsNoTracking()
                on enrollment.ClassSectionId equals section.Id

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on section.AcademicYearId equals academicYear.Id

            join school in _dbContext.Schools.AsNoTracking()
                on academicYear.SchoolId equals school.Id

            join grade in _dbContext.Grades.AsNoTracking()
                on section.GradeId equals grade.Id

            where enrollment.StudentId == studentId

            orderby enrollment.EnrolledAtUtc

            select new StudentEnrollmentHistoryResponse(
                enrollment.Id,

                school.Id,
                school.Name,

                academicYear.Id,
                academicYear.Name,

                grade.Id,
                grade.GradeNumber,
                grade.Name,

                section.Id,
                section.Name,

                enrollment.EnrolledAtUtc,
                enrollment.EndedAtUtc,

                enrollment.Status
            )
        ).ToListAsync(cancellationToken);

        // ساخت پاسخ نهایی کارت سوانح
        var response = new StudentRecordResponse(
            student.Id,

            student.Name,
            student.FatherName,
            student.GrandfatherName,
            student.MotherName,
            student.BirthDate,
            student.BirthYear,
            student.BirthPlace,

            student.Province,
            student.District,
            student.Village,
            student.CurrentAddress,
            student.PermanentAddress,

            student.Gender,
            student.Nationality,
            student.Religion,

            student.FatherOccupation,
            student.FatherEducationLevel,
            student.MotherTongue,
            student.FatherTongue,
            student.FatherTazkiraNumber,
            student.GuardianName,
            student.GuardianPhone,

            student.StudentTazkiraNumber,
            student.FoundationNumber,

            student.HealthStatus,
            student.PhotoPath,

            student.CreatedAtUtc,
            student.IsActive,

            enrollments
        );

        return Ok(response);
    }
}