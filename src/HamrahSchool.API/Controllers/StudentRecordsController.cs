using System.Security.Claims;
using HamrahSchool.API.Contracts.Students;
using HamrahSchool.API.Services;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/students")]
public class StudentRecordsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly SchoolAccessService _schoolAccessService;

    public StudentRecordsController(
        SchoolDbContext dbContext,
        SchoolAccessService schoolAccessService)
    {
        _dbContext = dbContext;
        _schoolAccessService = schoolAccessService;
    }

    // دریافت مشخصات هویتی و تمام پرونده‌ها و سوابق تعلیمی شاگرد
    [HttpGet("{studentId:guid}/record")]
    public async Task<ActionResult<StudentRecordResponse>> GetRecord(
        Guid studentId,
        CancellationToken cancellationToken)
    {
        // شناسایی کاربر جاری
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        // دریافت فهرست مکاتبی که کاربر اجازه مشاهده آن‌ها را دارد
        var accessibleSchoolIds =
            await _schoolAccessService.GetAccessibleSchoolIdsAsync(
                userId,
                cancellationToken);

        if (accessibleSchoolIds.Count == 0)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر در سوابق مکاتب قابل‌دسترسی پیدا نشد."
            });
        }

        // فقط پرونده‌های متعلق به مکاتب مجاز دریافت می‌شوند
        var schoolRecords = await (
            from schoolRecord in _dbContext.StudentSchoolRecords.AsNoTracking()

            join school in _dbContext.Schools.AsNoTracking()
                on schoolRecord.SchoolId equals school.Id

            where schoolRecord.StudentId == studentId
                  && accessibleSchoolIds.Contains(schoolRecord.SchoolId)

            orderby schoolRecord.AdmissionDate

            select new
            {
                Record = schoolRecord,
                SchoolName = school.Name
            }
        ).ToListAsync(cancellationToken);

        if (schoolRecords.Count == 0)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر در سوابق مکاتب قابل‌دسترسی پیدا نشد."
            });
        }

        var schoolRecordIds = schoolRecords
            .Select(item => item.Record.Id)
            .ToList();

        // هویت شاگرد فقط پس از احراز وجود پرونده مجاز دریافت می‌شود
        var student = await _dbContext.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == studentId,
                cancellationToken);

        if (student is null)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر پیدا نشد."
            });
        }

        // دریافت تاریخچه تغییر وضعیت تمام پرونده‌های شاگرد
        var statusHistoryRows = await _dbContext
            .StudentSchoolRecordStatusHistories
            .AsNoTracking()
            .Where(history =>
                schoolRecordIds.Contains(history.StudentSchoolRecordId))
            .OrderBy(history => history.ChangedAtUtc)
            .Select(history => new
            {
                history.StudentSchoolRecordId,

                History = new StudentSchoolRecordStatusHistoryResponse(
                    history.Id,
                    history.PreviousStatus,
                    history.NewStatus,
                    history.ChangedAtUtc,
                    history.Reason,
                    history.ChangedByUserId
                )
            })
            .ToListAsync(cancellationToken);

        // دریافت تاریخچه ثبت‌نام‌های تمام پرونده‌ها
        var enrollmentRows = await (
            from enrollment in _dbContext.StudentEnrollments.AsNoTracking()

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on enrollment.AcademicYearId equals academicYear.Id

            join section in _dbContext.ClassSections.AsNoTracking()
                on enrollment.ClassSectionId equals section.Id

            join grade in _dbContext.Grades.AsNoTracking()
                on section.GradeId equals grade.Id

            where schoolRecordIds.Contains(
                enrollment.StudentSchoolRecordId)

            orderby enrollment.EnrolledAtUtc

            select new
            {
                enrollment.StudentSchoolRecordId,

                History = new StudentEnrollmentHistoryResponse(
                    enrollment.Id,

                    academicYear.Id,
                    academicYear.Name,

                    grade.Id,
                    grade.GradeNumber,
                    grade.Name,

                    section.Id,
                    section.Name,

                    enrollment.EnrolledAtUtc,
                    enrollment.EndedAtUtc,

                    enrollment.Status,

                    Array.Empty<StudentEnrollmentClassChangeHistoryResponse>()
                )
            }
        ).ToListAsync(cancellationToken);

        // دریافت تاریخچه تغییر صنف برای تمام ثبت‌نام‌های شاگرد
        var enrollmentIds = enrollmentRows
            .Select(row => row.History.EnrollmentId)
            .ToList();

        var classChangeRows = await (
            from change in _dbContext.StudentEnrollmentClassChanges.AsNoTracking()

            join previousSection in _dbContext.ClassSections.AsNoTracking()
                on change.PreviousClassSectionId equals previousSection.Id

            join newSection in _dbContext.ClassSections.AsNoTracking()
                on change.NewClassSectionId equals newSection.Id

            where enrollmentIds.Contains(change.StudentEnrollmentId)

            orderby change.ChangedAtUtc

            select new
            {
                change.StudentEnrollmentId,

                History = new StudentEnrollmentClassChangeHistoryResponse(
                    change.Id,

                    previousSection.Id,
                    previousSection.Name,

                    newSection.Id,
                    newSection.Name,

                    change.ChangedAtUtc,
                    change.Reason
                )
            }
        ).ToListAsync(cancellationToken);

        // ساخت تاریخچه جداگانه برای هر پرونده مکتبی
        var recordResponses = schoolRecords
            .Select(item =>
            {
                var record = item.Record;

                // تاریخچه وضعیت همین پرونده
                var statusHistory = statusHistoryRows
                    .Where(row =>
                        row.StudentSchoolRecordId == record.Id)
                    .Select(row => row.History)
                    .ToList();

                // تاریخچه ثبت‌نام‌های همین پرونده
                var enrollments = enrollmentRows
                    .Where(row =>
                        row.StudentSchoolRecordId == record.Id)
                    .Select(row => row.History with
                    {
                        ClassChanges = classChangeRows
                            .Where(change =>
                                change.StudentEnrollmentId == row.History.EnrollmentId)
                            .Select(change => change.History)
                            .ToList()
                    })
                    .ToList();

                return new StudentSchoolRecordHistoryResponse(
                    record.Id,

                    record.SchoolId,
                    item.SchoolName,

                    record.StudentNumber,
                    record.FoundationNumber,

                    record.AdmissionDate,
                    record.Status,

                    record.CreatedAtUtc,
                    record.UpdatedAtUtc,

                    statusHistory,
                    enrollments
                );
            })
            .ToList();

        // ساخت پاسخ نهایی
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

            student.HealthStatus,
            student.PhotoPath,

            student.CreatedAtUtc,
            student.IsActive,

            recordResponses
        );

        return Ok(response);
    }
}
