using HamrahSchool.API.Contracts.Students;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/students")]
public class StudentsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;

    public StudentsController(SchoolDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // دریافت فهرست شاگردان فعال یک مکتب
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StudentResponse>>> GetAll(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        var schoolExists = await _dbContext.Schools
            .AnyAsync(s => s.Id == schoolId, cancellationToken);

        if (!schoolExists)
            return NotFound(new { message = "مکتب موردنظر پیدا نشد." });

        var records = await (
            from student in _dbContext.Students.AsNoTracking()

            join enrollment in _dbContext.StudentEnrollments.AsNoTracking()
                on student.Id equals enrollment.StudentId

            join section in _dbContext.ClassSections.AsNoTracking()
                on enrollment.ClassSectionId equals section.Id

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on section.AcademicYearId equals academicYear.Id

            where academicYear.SchoolId == schoolId
                  && enrollment.Status == EnrollmentStatus.Active

            orderby student.Name

            select new
            {
                Student = student,
                Enrollment = enrollment
            }
        ).ToListAsync(cancellationToken);

        var students = records
            .Select(record => ToResponse(
                record.Student,
                record.Enrollment))
            .ToList();

        return Ok(students);
    }

    // دریافت مشخصات یک شاگرد در سوابق مکتب
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentResponse>> GetById(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var record = await (
            from student in _dbContext.Students.AsNoTracking()

            join enrollment in _dbContext.StudentEnrollments.AsNoTracking()
                on student.Id equals enrollment.StudentId

            join section in _dbContext.ClassSections.AsNoTracking()
                on enrollment.ClassSectionId equals section.Id

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on section.AcademicYearId equals academicYear.Id

            where student.Id == id
                  && academicYear.SchoolId == schoolId

            orderby
                enrollment.Status == EnrollmentStatus.Active descending,
                enrollment.EnrolledAtUtc descending

            select new
            {
                Student = student,
                Enrollment = enrollment
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (record is null)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر در سوابق این مکتب پیدا نشد."
            });
        }

        return Ok(ToResponse(record.Student, record.Enrollment));
    }

    // ثبت شاگرد جدید همراه با ثبت‌نام در بخش صنفی
    [HttpPost]
    public async Task<ActionResult<StudentResponse>> Create(
        Guid schoolId,
        CreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new
            {
                message = "نام شاگرد الزامی است."
            });
        }

        if (request.Name.Trim().Length > 150)
        {
            return BadRequest(new
            {
                message = "نام شاگرد نمی‌تواند بیشتر از ۱۵۰ حرف باشد."
            });
        }

        if (string.IsNullOrWhiteSpace(request.FatherName))
        {
            return BadRequest(new
            {
                message = "نام پدر شاگرد الزامی است."
            });
        }

        if (request.FatherName.Trim().Length > 150)
        {
            return BadRequest(new
            {
                message = "نام پدر نمی‌تواند بیشتر از ۱۵۰ حرف باشد."
            });
        }

        if (request.ClassSectionId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "انتخاب بخش صنفی الزامی است."
            });
        }

        var schoolExists = await _dbContext.Schools
            .AnyAsync(s => s.Id == schoolId, cancellationToken);

        if (!schoolExists)
        {
            return NotFound(new
            {
                message = "مکتب موردنظر پیدا نشد."
            });
        }

        // بررسی تعلق بخش صنفی به مکتب و سال تعلیمی فعال
        var sectionBelongsToSchool = await _dbContext.ClassSections
            .AnyAsync(
                section =>
                    section.Id == request.ClassSectionId
                    && section.IsActive
                    && _dbContext.AcademicYears.Any(
                        year =>
                            year.Id == section.AcademicYearId
                            && year.SchoolId == schoolId
                            && year.IsActive),
                cancellationToken);

        if (!sectionBelongsToSchool)
        {
            return BadRequest(new
            {
                message = "بخش صنفی انتخاب‌شده معتبر نیست یا به این مکتب تعلق ندارد."
            });
        }

        // ایجاد موجودیت شاگرد
        var student = new Student(
            request.Name,
            request.FatherName
        );

        // ذخیره مشخصات عمومی و خانوادگی
        student.UpdatePersonalInformation(
            request.BirthYear,
            request.FatherOccupation,
            request.MotherTongue,
            request.FatherTongue,
            request.StudentTazkiraNumber,
            request.FatherTazkiraNumber,
            request.FoundationNumber,
            request.FatherEducationLevel,
            request.HealthStatus,
            request.PhotoPath
        );

        // ذخیره مشخصات تکمیلی کارت سوانح
        student.UpdateCardInformation(
            request.GrandfatherName,
            request.MotherName,
            request.BirthDate,
            request.BirthPlace,
            request.Province,
            request.District,
            request.Village,
            request.Gender,
            request.Nationality,
            request.Religion,
            request.GuardianName,
            request.GuardianPhone,
            request.CurrentAddress,
            request.PermanentAddress
        );

        // ایجاد ثبت‌نام فعال شاگرد در بخش صنفی
        var enrollment = new StudentEnrollment(
            student.Id,
            request.ClassSectionId
        );

        _dbContext.Students.Add(student);
        _dbContext.StudentEnrollments.Add(enrollment);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var response = ToResponse(student, enrollment);

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                schoolId,
                id = student.Id
            },
            response
        );
    }

    // تبدیل اطلاعات شاگرد و ثبت‌نام به پاسخ API
   private static StudentResponse ToResponse(
    Student student,
    StudentEnrollment enrollment)
{
    return new StudentResponse(
        student.Id,
        enrollment.Id,
        enrollment.ClassSectionId,
        enrollment.EnrolledAtUtc,
        enrollment.Status,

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

        student.StudentTazkiraNumber,
        student.FatherTazkiraNumber,
        student.FoundationNumber,

        student.GuardianName,
        student.GuardianPhone,

        student.HealthStatus,
        student.PhotoPath,

        student.CreatedAtUtc,
        student.IsActive
    );
}}
