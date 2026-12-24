using System.Data;
using System.Globalization;
using System.Security.Claims;
using HamrahSchool.API.Contracts.Students;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/schools/{schoolId:guid}/students")]
public class StudentsController : ControllerBase
{
    private readonly SchoolDbContext _dbContext;
    private readonly SchoolAccessService _schoolAccessService;

    public StudentsController(
        SchoolDbContext dbContext,
        SchoolAccessService schoolAccessService)
    {
        _dbContext = dbContext;
        _schoolAccessService = schoolAccessService;
    }

    // دریافت فهرست شاگردان فعال با جستجو و صفحه‌بندی
    [HttpGet]
    public async Task<ActionResult<StudentListResponse>> GetAll(
        Guid schoolId,
        [FromQuery] string? search,
        [FromQuery] Guid? academicYearId = null,
        [FromQuery] Guid? gradeId = null,
        [FromQuery] Guid? classSectionId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!await HasStudentAccessAsync(schoolId, false, cancellationToken))
            return Forbid();


        if (page < 1)
        {
            return BadRequest(new
            {
                message = "شماره صفحه باید حداقل ۱ باشد."
            });
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                message = "اندازه صفحه باید بین ۱ تا ۱۰۰ باشد."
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

        if (academicYearId.HasValue)
        {
            var selectedAcademicYear = await _dbContext.AcademicYears
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    year => year.Id == academicYearId.Value
                            && year.SchoolId == schoolId,
                    cancellationToken);

            if (selectedAcademicYear is null)
            {
                return NotFound(new
                {
                    message = "سال تعلیمی انتخاب‌شده در این مکتب پیدا نشد."
                });
            }

            if (selectedAcademicYear.Status !=
                HamrahSchool.Core.Enums.AcademicYearStatus.Active)
            {
                return BadRequest(new
                {
                    message = "فهرست شاگردان فقط برای سال تعلیمی فعال قابل دریافت است."
                });
            }
        }

        var query =
            from schoolRecord in _dbContext.StudentSchoolRecords.AsNoTracking()

            join student in _dbContext.Students.AsNoTracking()
                on schoolRecord.StudentId equals student.Id

            join enrollment in _dbContext.StudentEnrollments.AsNoTracking()
                on schoolRecord.Id equals enrollment.StudentSchoolRecordId

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on enrollment.AcademicYearId equals academicYear.Id

            where schoolRecord.SchoolId == schoolId
                  && schoolRecord.Status == StudentSchoolRecordStatus.Active
                  && student.IsActive
                  && enrollment.Status == EnrollmentStatus.Active
                  && academicYear.SchoolId == schoolId
                  && academicYear.Status ==
                     HamrahSchool.Core.Enums.AcademicYearStatus.Active
                  && (!academicYearId.HasValue
                      || academicYear.Id == academicYearId.Value)
                  && (!classSectionId.HasValue
                      || enrollment.ClassSectionId == classSectionId.Value)
                  && (!gradeId.HasValue
                      || _dbContext.ClassSections.Any(section =>
                          section.Id == enrollment.ClassSectionId
                          && section.GradeId == gradeId.Value
                          && section.IsActive))

            select new
            {
                Student = student,
                SchoolRecord = schoolRecord,
                Enrollment = enrollment
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(item =>
                item.Student.Name.Contains(term)
                || item.Student.FatherName.Contains(term)
                || item.SchoolRecord.StudentNumber.Contains(term)
                || (item.SchoolRecord.FoundationNumber != null
                    && item.SchoolRecord.FoundationNumber.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var records = await query
            .OrderBy(item => item.Student.Name)
            .ThenBy(item => item.SchoolRecord.StudentNumber)
            .ThenBy(item => item.Student.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var students = records
            .Select(item => ToResponse(
                item.Student,
                item.SchoolRecord,
                item.Enrollment))
            .ToList();

        return Ok(new StudentListResponse(
            students,
            totalCount,
            page,
            pageSize));
    }

    // دریافت مشخصات شاگرد در پرونده یک مکتب
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentResponse>> GetById(
        Guid schoolId,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await HasStudentAccessAsync(schoolId, false, cancellationToken))
            return Forbid();


        var record = await (
            from schoolRecord in _dbContext.StudentSchoolRecords.AsNoTracking()

            join student in _dbContext.Students.AsNoTracking()
                on schoolRecord.StudentId equals student.Id

            join enrollment in _dbContext.StudentEnrollments.AsNoTracking()
                on schoolRecord.Id equals enrollment.StudentSchoolRecordId
            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on enrollment.AcademicYearId equals academicYear.Id

            where schoolRecord.SchoolId == schoolId
                  && student.Id == id
                  && schoolRecord.Status == StudentSchoolRecordStatus.Active
                  && student.IsActive
                  && enrollment.Status == EnrollmentStatus.Active
                  && academicYear.SchoolId == schoolId
                  && academicYear.Status == HamrahSchool.Core.Enums.AcademicYearStatus.Active

            orderby
                enrollment.Status == EnrollmentStatus.Active descending,
                enrollment.EnrolledAtUtc descending

            select new
            {
                Student = student,
                SchoolRecord = schoolRecord,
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

        return Ok(ToResponse(
            record.Student,
            record.SchoolRecord,
            record.Enrollment));
    }


    // ویرایش مشخصات شاگرد و شماره اساس پرونده در همین مکتب
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid schoolId,
        Guid id,
        UpdateStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasStudentAccessAsync(schoolId, true, cancellationToken))
            return Forbid();


        if (string.IsNullOrWhiteSpace(request.Name)
            || request.Name.Trim().Length > 150)
        {
            return BadRequest(new
            {
                message = "نام شاگرد الزامی است و نباید بیشتر از ۱۵۰ حرف باشد."
            });
        }

        if (string.IsNullOrWhiteSpace(request.FatherName)
            || request.FatherName.Trim().Length > 150)
        {
            return BadRequest(new
            {
                message = "نام پدر الزامی است و نباید بیشتر از ۱۵۰ حرف باشد."
            });
        }

        if (request.FoundationNumber?.Trim().Length > 100)
        {
            return BadRequest(new
            {
                message = "شماره اساس نمی‌تواند بیشتر از ۱۰۰ حرف باشد."
            });
        }

        var schoolRecord = await _dbContext.StudentSchoolRecords
            .FirstOrDefaultAsync(
                record => record.SchoolId == schoolId
                          && record.StudentId == id,
                cancellationToken);

        if (schoolRecord is null)
        {
            return NotFound(new
            {
                message = "پرونده شاگرد در این مکتب پیدا نشد."
            });
        }

        var recordsInOtherSchools = await _dbContext.StudentSchoolRecords
            .CountAsync(record => record.StudentId == id, cancellationToken);

        if (recordsInOtherSchools > 1)
        {
            return Conflict(new
            {
                message = "این شاگرد در بیش از یک مکتب پرونده دارد. ویرایش اطلاعات هویتی مشترک از مسیر یک مکتب مجاز نیست."
            });
        }

        var student = await _dbContext.Students
            .FirstOrDefaultAsync(
                item => item.Id == id,
                cancellationToken);

        if (student is null)
        {
            return NotFound(new
            {
                message = "شاگرد موردنظر پیدا نشد."
            });
        }

        // ابتدا اقارب اعتبارسنجی شوند تا درخواست نامعتبر
        // هیچ‌یک از اطلاعات شاگرد را تغییر ندهد.
        try
        {
            student.UpdateCloseRelatives(
                request.BrotherName,
                request.PaternalUncleName,
                request.MaternalUncleName,
                request.PaternalCousinName,
                request.MaternalCousinName
            );
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        student.SetName(request.Name);
        student.SetFatherName(request.FatherName);

        student.UpdatePersonalInformation(
            request.BirthYear,
            request.FatherOccupation,
            request.MotherTongue,
            request.FatherTongue,
            request.StudentTazkiraNumber,
            request.FatherTazkiraNumber,
            request.FatherEducationLevel,
            request.HealthStatus,
            request.PhotoPath
        );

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

        schoolRecord.UpdateFoundationNumber(request.FoundationNumber);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // ثبت شاگرد جدید، ایجاد پرونده مکتبی و ثبت‌نام سال تعلیمی
    [HttpPost]
    public async Task<ActionResult<StudentResponse>> Create(
        Guid schoolId,
        CreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasStudentAccessAsync(schoolId, true, cancellationToken))
            return Forbid();


        // نام و نام پدر فقط هنگام ایجاد هویت جدید الزامی هستند.
        if (!request.StudentId.HasValue)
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
        }

        if (request.ClassSectionId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "انتخاب بخش صنفی الزامی است."
            });
        }

        var admissionDate = request.AdmissionDate
            ?? DateOnly.FromDateTime(DateTime.UtcNow);

        if (admissionDate == default)
        {
            return BadRequest(new
            {
                message = "تاریخ شمولیت معتبر نیست."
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

        // دریافت بخش صنفی و سال تعلیمی مربوط به آن
        var section = await (
            from classSection in _dbContext.ClassSections.AsNoTracking()

            join academicYear in _dbContext.AcademicYears.AsNoTracking()
                on classSection.AcademicYearId equals academicYear.Id

            where classSection.Id == request.ClassSectionId
                  && classSection.IsActive
                  && academicYear.SchoolId == schoolId
                  && academicYear.Status ==
                     HamrahSchool.Core.Enums.AcademicYearStatus.Active

            select new
            {
                ClassSectionId = classSection.Id,
                AcademicYearId = academicYear.Id
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (section is null)
        {
            return BadRequest(new
            {
                message = "بخش صنفی انتخاب‌شده معتبر نیست یا به سال تعلیمی فعال این مکتب تعلق ندارد."
            });
        }

        // تراکنش برای جلوگیری از تولید شماره شاگردی تکراری
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        Student student;
        StudentSchoolRecord schoolRecord;

        if (request.StudentId.HasValue)
        {
            // استفاده از هویت اصلی شاگرد موجود
            var existingStudent = await _dbContext.Students
                .FirstOrDefaultAsync(
                    s => s.Id == request.StudentId.Value,
                    cancellationToken);

            if (existingStudent is null)
            {
                return NotFound(new
                {
                    message = "شاگرد با شناسه ارسال‌شده پیدا نشد."
                });
            }

            student = existingStudent;

            // بررسی پرونده شاگرد در همین مکتب
            var existingSchoolRecord = await _dbContext.StudentSchoolRecords
                .FirstOrDefaultAsync(
                    r => r.StudentId == student.Id
                         && r.SchoolId == schoolId,
                    cancellationToken);

            if (existingSchoolRecord is null)
            {
                // شاگرد در مکتب دیگری پرونده دارد؛
                // برای این مکتب پرونده جدید ایجاد می‌شود.
                var studentNumber = await GenerateStudentNumberAsync(
                    schoolId,
                    cancellationToken);

                schoolRecord = new StudentSchoolRecord(
                    student.Id,
                    schoolId,
                    studentNumber,
                    request.FoundationNumber,
                    admissionDate);

                _dbContext.StudentSchoolRecords.Add(schoolRecord);
            }
            else
            {
                schoolRecord = existingSchoolRecord;

                if (schoolRecord.Status == StudentSchoolRecordStatus.Graduated
                    || schoolRecord.Status == StudentSchoolRecordStatus.Dismissed)
                {
                    return BadRequest(new
                    {
                        message = "برای پرونده فارغ‌شده یا منفک‌شده ثبت‌نام جدید مجاز نیست."
                    });
                }

                if (schoolRecord.Status != StudentSchoolRecordStatus.Active
                    && schoolRecord.Status != StudentSchoolRecordStatus.Absent
                    && schoolRecord.Status != StudentSchoolRecordStatus.Withdrawn)
                {
                    return BadRequest(new
                    {
                        message = "وضعیت فعلی پرونده اجازه ثبت‌نام مجدد نمی‌دهد."
                    });
                }
            }
        }
        else
        {
            // ایجاد هویت اصلی شاگرد جدید
            student = new Student(
                request.Name!,
                request.FatherName!);

            student.UpdatePersonalInformation(
                request.BirthYear,
                request.FatherOccupation,
                request.MotherTongue,
                request.FatherTongue,
                request.StudentTazkiraNumber,
                request.FatherTazkiraNumber,
                request.FatherEducationLevel,
                request.HealthStatus,
                request.PhotoPath
            );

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

            var studentNumber = await GenerateStudentNumberAsync(
                schoolId,
                cancellationToken);

            schoolRecord = new StudentSchoolRecord(
                student.Id,
                schoolId,
                studentNumber,
                request.FoundationNumber,
                admissionDate
            );

            _dbContext.Students.Add(student);
            _dbContext.StudentSchoolRecords.Add(schoolRecord);
        }

        // اقارب نزدیک فقط هنگام ایجاد هویت جدید ثبت می‌شوند.
        // ثبت‌نام مجدد یا ایجاد پرونده در مکتب دیگر نباید
        // اطلاعات خانوادگی هویت موجود را تغییر دهد.
        if (!request.StudentId.HasValue)
        {
            try
            {
                student.UpdateCloseRelatives(
                    request.BrotherName,
                    request.PaternalUncleName,
                    request.MaternalUncleName,
                    request.PaternalCousinName,
                    request.MaternalCousinName
                );
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // جلوگیری از ثبت‌نام تکراری همین پرونده در همین سال
        var enrollmentExists = await _dbContext.StudentEnrollments
            .AnyAsync(
                e => e.StudentSchoolRecordId == schoolRecord.Id
                     && e.AcademicYearId == section.AcademicYearId,
                cancellationToken);

        if (enrollmentExists)
        {
            return Conflict(new
            {
                message = "این شاگرد قبلاً در سال تعلیمی فعال ثبت‌نام شده است."
            });
        }

        // فعال‌سازی دوباره پرونده و ثبت تاریخچه تغییر وضعیت
        if (schoolRecord.Status == StudentSchoolRecordStatus.Absent
            || schoolRecord.Status == StudentSchoolRecordStatus.Withdrawn)
        {
            var previousStatus = schoolRecord.Status;

            var reason = previousStatus == StudentSchoolRecordStatus.Absent
                ? "شاگرد پس از محرومیت از امتحان، در سال تعلیمی جدید دوباره ثبت‌نام شد."
                : "شاگرد پس از ترک‌تحصیل، در سال تعلیمی جدید دوباره ثبت‌نام شد.";

            schoolRecord.ChangeStatus(StudentSchoolRecordStatus.Active);

            var statusHistory = new StudentSchoolRecordStatusHistory(
                schoolRecord.Id,
                previousStatus,
                StudentSchoolRecordStatus.Active,
                reason);

            _dbContext.StudentSchoolRecordStatusHistories.Add(statusHistory);
        }

        // ایجاد ثبت‌نام جدید در سال تعلیمی
        var enrollment = new StudentEnrollment(
            schoolRecord.Id,
            section.AcademicYearId,
            section.ClassSectionId
        );

        _dbContext.StudentEnrollments.Add(enrollment);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        var response = ToResponse(
            student,
            schoolRecord,
            enrollment);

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


    // تغییر صنف شاگرد در جریان سال تعلیمی همراه با ثبت تاریخچه
    [HttpPut("{id:guid}/class-section")]
    public async Task<IActionResult> ChangeClassSection(
        Guid schoolId,
        Guid id,
        ChangeStudentClassSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await HasStudentAccessAsync(schoolId, true, cancellationToken))
            return Forbid();


        if (request.ClassSectionId == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "انتخاب صنف جدید الزامی است."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                message = "دلیل تغییر صنف الزامی است."
            });
        }

        if (request.Reason.Trim().Length > 500)
        {
            return BadRequest(new
            {
                message = "دلیل تغییر صنف نمی‌تواند بیشتر از ۵۰۰ حرف باشد."
            });
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var schoolRecord = await _dbContext.StudentSchoolRecords
            .FirstOrDefaultAsync(
                record => record.SchoolId == schoolId
                          && record.StudentId == id,
                cancellationToken);

        if (schoolRecord is null)
        {
            return NotFound(new
            {
                message = "پرونده شاگرد در این مکتب پیدا نشد."
            });
        }

        if (schoolRecord.Status != StudentSchoolRecordStatus.Active)
        {
            return Conflict(new
            {
                message = "تغییر صنف فقط برای پرونده‌های فعال مجاز است."
            });
        }

        var studentIsActive = await _dbContext.Students
            .AnyAsync(
                student => student.Id == id && student.IsActive,
                cancellationToken);

        if (!studentIsActive)
        {
            return Conflict(new
            {
                message = "هویت اصلی این شاگرد غیرفعال است."
            });
        }

        var enrollment = await (
            from item in _dbContext.StudentEnrollments

            join academicYear in _dbContext.AcademicYears
                on item.AcademicYearId equals academicYear.Id

            where item.StudentSchoolRecordId == schoolRecord.Id
                  && item.Status == EnrollmentStatus.Active
                  && academicYear.SchoolId == schoolId
                  && academicYear.Status ==
                     HamrahSchool.Core.Enums.AcademicYearStatus.Active

            select item
        ).FirstOrDefaultAsync(cancellationToken);

        if (enrollment is null)
        {
            return Conflict(new
            {
                message = "برای این شاگرد ثبت‌نام فعال در سال تعلیمی جاری پیدا نشد."
            });
        }

        var newSection = await _dbContext.ClassSections
            .FirstOrDefaultAsync(
                section => section.Id == request.ClassSectionId
                           && section.AcademicYearId == enrollment.AcademicYearId
                           && section.IsActive,
                cancellationToken);

        if (newSection is null)
        {
            return BadRequest(new
            {
                message = "صنف جدید معتبر نیست، غیرفعال است یا به سال تعلیمی جاری تعلق ندارد."
            });
        }

        if (enrollment.ClassSectionId == newSection.Id)
        {
            return BadRequest(new
            {
                message = "شاگرد هم‌اکنون در همین صنف ثبت‌نام است."
            });
        }

        var previousClassSectionId = enrollment.ClassSectionId;

        enrollment.ChangeClassSection(newSection.Id);

        var history = new StudentEnrollmentClassChange(
            enrollment.Id,
            enrollment.AcademicYearId,
            previousClassSectionId,
            newSection.Id,
            request.Reason);

        _dbContext.StudentEnrollmentClassChanges.Add(history);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return NoContent();
    }

    private async Task<bool> HasStudentAccessAsync(
        Guid schoolId,
        bool manage,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId))
            return false;

        return manage
            ? await _schoolAccessService.CanManageStudentsAsync(
                schoolId, userId, cancellationToken)
            : await _schoolAccessService.CanViewStudentsAsync(
                schoolId, userId, cancellationToken);
    }

    // تولید شماره شاگردی بر اساس آخرین شماره همین مکتب
    private async Task<string> GenerateStudentNumberAsync(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        var existingNumbers = await _dbContext.StudentSchoolRecords
            .Where(record => record.SchoolId == schoolId)
            .Select(record => record.StudentNumber)
            .ToListAsync(cancellationToken);

        var highestNumber = existingNumbers
            .Select(ParseStudentNumber)
            .DefaultIfEmpty(0)
            .Max();

        return $"STD-{highestNumber + 1:D4}";
    }

    private static int ParseStudentNumber(string studentNumber)
    {
        if (studentNumber.StartsWith(
                "STD-",
                StringComparison.OrdinalIgnoreCase)
            && int.TryParse(
                studentNumber.AsSpan(4),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var number))
        {
            return number;
        }

        return 0;
    }

    // تبدیل موجودیت‌ها به پاسخ API
    private static StudentResponse ToResponse(
        Student student,
        StudentSchoolRecord schoolRecord,
        StudentEnrollment enrollment)
    {
        return new StudentResponse(
            student.Id,

            schoolRecord.Id,
            schoolRecord.SchoolId,
            schoolRecord.StudentNumber,
            schoolRecord.FoundationNumber,
            schoolRecord.AdmissionDate,
            schoolRecord.Status,

            enrollment.Id,
            enrollment.AcademicYearId,
            enrollment.ClassSectionId,
            enrollment.EnrolledAtUtc,
            enrollment.EndedAtUtc,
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

            student.GuardianName,
            student.GuardianPhone,

            student.BrotherName,
            student.PaternalUncleName,
            student.MaternalUncleName,
            student.PaternalCousinName,
            student.MaternalCousinName,

            student.HealthStatus,
            student.PhotoPath,

            student.CreatedAtUtc,
            student.IsActive
        );
    }
}