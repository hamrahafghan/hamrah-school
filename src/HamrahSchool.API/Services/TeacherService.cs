using System.Data;
using HamrahSchool.API.Contracts.Teachers;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public class TeacherService
{
    private readonly SchoolDbContext _db;

    public TeacherService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<TeacherListResponse> GetListAsync(
    Guid schoolId,
    string? search = null,
    bool? isActive = null,
    int page = 1,
    int pageSize = 20,
    CancellationToken cancellationToken = default)
{
    if (schoolId == Guid.Empty)
        throw new ArgumentException("شناسه مکتب معتبر نیست.");

    page = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);

    var query = _db.Teachers
        .AsNoTracking()
        .Where(t => t.SchoolId == schoolId);

    if (isActive.HasValue)
        query = query.Where(t => t.IsActive == isActive.Value);

    if (!string.IsNullOrWhiteSpace(search))
    {
        var term = search.Trim();

        query = query.Where(t =>
            t.TeacherNumber.Contains(term) ||
            t.FirstName.Contains(term) ||
            t.LastName.Contains(term) ||
            t.FatherName.Contains(term) ||
            (t.NationalId != null && t.NationalId.Contains(term)) ||
            (t.PhoneNumber != null && t.PhoneNumber.Contains(term)));
    }

    var totalCount = await query.CountAsync(cancellationToken);

    var teachers = await query
        .OrderBy(t => t.TeacherNumber)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(t => new TeacherResponse(
            t.Id,
            t.SchoolId,
            t.TeacherNumber,
            t.FirstName,
            t.LastName,
            t.FatherName,
            t.GrandfatherName,
            t.Gender,
            t.DateOfBirth,
            t.NationalId,
            t.PhoneNumber,
            t.PermanentAddress,
            t.CurrentAddress,
            t.PhotoPath,
            t.WeeklyTeachingHours,
            t.HasPrimaryClassroomQualification,
            t.CreatedAtUtc,
            t.IsActive))
        .ToListAsync(cancellationToken);

    return new TeacherListResponse(
        teachers,
        totalCount,
        page,
        pageSize);
}

    public async Task<TeacherResponse?> GetByIdAsync(
    Guid schoolId,
    Guid teacherId,
    CancellationToken cancellationToken = default)
{
    var teacher = await _db.Teachers
        .AsNoTracking()
        .FirstOrDefaultAsync(
            t => t.Id == teacherId && t.SchoolId == schoolId,
            cancellationToken);

    return teacher == null ? null : ToResponse(teacher);
}

    public async Task<TeacherResponse> CreateAsync(
        Guid schoolId,
        CreateTeacherRequest request,
        CancellationToken cancellationToken = default)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب معتبر نیست.");

        // شروع تراکنش سریال‌شده برای جلوگیری از تولید شماره تکراری
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var schoolExists = await _db.Schools
            .AnyAsync(s => s.Id == schoolId, cancellationToken);

        if (!schoolExists)
            throw new KeyNotFoundException("مکتب موردنظر پیدا نشد.");

        var nationalId = Normalize(request.NationalId);

        // شماره تذکره در هر مکتب باید یکتا باشد
        if (nationalId != null)
        {
            var nationalIdExists = await _db.Teachers
                .AnyAsync(
                    t => t.SchoolId == schoolId &&
                         t.NationalId == nationalId,
                    cancellationToken);

            if (nationalIdExists)
                throw new InvalidOperationException(
                    "این شماره تذکره قبلاً برای استاد دیگری در این مکتب ثبت شده است.");
        }

        // پیدا کردن بزرگ‌ترین شماره قبلی؛ حتی استادان غیرفعال نیز لحاظ می‌شوند
        var existingNumbers = await _db.Teachers
            .Where(t => t.SchoolId == schoolId)
            .Select(t => t.TeacherNumber)
            .ToListAsync(cancellationToken);

        var maxNumber = 0;

        foreach (var number in existingNumbers)
        {
            if (number.StartsWith("TCH-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(number.AsSpan(4), out var parsed) &&
                parsed > maxNumber)
            {
                maxNumber = parsed;
            }
        }

        var teacherNumber = $"TCH-{maxNumber + 1:D4}";

        var teacher = new Teacher(
            schoolId,
            teacherNumber,
            request.FirstName,
            request.LastName,
            request.FatherName,
            request.Gender);

        teacher.UpdatePersonalInfo(
            request.FirstName,
            request.LastName,
            request.FatherName,
            request.GrandfatherName,
            request.Gender,
            request.DateOfBirth,
            nationalId,
            request.PhoneNumber,
            request.PermanentAddress,
            request.CurrentAddress);

        teacher.SetWeeklyTeachingHours(request.WeeklyTeachingHours);
        teacher.SetPrimaryClassroomQualification(
            request.HasPrimaryClassroomQualification);

        _db.Teachers.Add(teacher);

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToResponse(teacher);
    }

    public async Task<TeacherResponse?> UpdateAsync(
    Guid schoolId,
    Guid teacherId,
    UpdateTeacherRequest request,
    CancellationToken cancellationToken = default)
{
    var teacher = await _db.Teachers.FirstOrDefaultAsync(
        t => t.Id == teacherId && t.SchoolId == schoolId,
        cancellationToken);

    if (teacher == null)
        return null;

    var nationalId = Normalize(request.NationalId);

    if (nationalId != null)
    {
        var duplicateNationalId = await _db.Teachers.AnyAsync(
            t => t.SchoolId == schoolId &&
                 t.Id != teacherId &&
                 t.NationalId == nationalId,
            cancellationToken);

        if (duplicateNationalId)
            throw new InvalidOperationException(
                "این شماره تذکره قبلاً برای استاد دیگری در این مکتب ثبت شده است.");
    }

    teacher.UpdatePersonalInfo(
        request.FirstName,
        request.LastName,
        request.FatherName,
        request.GrandfatherName,
        request.Gender,
        request.DateOfBirth,
        nationalId,
        request.PhoneNumber,
        request.PermanentAddress,
        request.CurrentAddress);

    teacher.SetWeeklyTeachingHours(request.WeeklyTeachingHours);
    teacher.SetPrimaryClassroomQualification(
        request.HasPrimaryClassroomQualification);

    await _db.SaveChangesAsync(cancellationToken);

    return ToResponse(teacher);
}

public async Task<TeacherResponse?> DeactivateAsync(
    Guid schoolId,
    Guid teacherId,
    CancellationToken cancellationToken = default)
{
    var teacher = await _db.Teachers.FirstOrDefaultAsync(
        t => t.Id == teacherId && t.SchoolId == schoolId,
        cancellationToken);

    if (teacher == null)
        return null;

    teacher.Deactivate();

    await _db.SaveChangesAsync(cancellationToken);

    return ToResponse(teacher);
}

public async Task<TeacherResponse?> ActivateAsync(
    Guid schoolId,
    Guid teacherId,
    CancellationToken cancellationToken = default)
{
    var teacher = await _db.Teachers.FirstOrDefaultAsync(
        t => t.Id == teacherId && t.SchoolId == schoolId,
        cancellationToken);

    if (teacher == null)
        return null;

    teacher.Activate();

    await _db.SaveChangesAsync(cancellationToken);

    return ToResponse(teacher);
}

    private static TeacherResponse ToResponse(Teacher teacher)
    {
        return new TeacherResponse(
            teacher.Id,
            teacher.SchoolId,
            teacher.TeacherNumber,
            teacher.FirstName,
            teacher.LastName,
            teacher.FatherName,
            teacher.GrandfatherName,
            teacher.Gender,
            teacher.DateOfBirth,
            teacher.NationalId,
            teacher.PhoneNumber,
            teacher.PermanentAddress,
            teacher.CurrentAddress,
            teacher.PhotoPath,
            teacher.WeeklyTeachingHours,
            teacher.HasPrimaryClassroomQualification,
            teacher.CreatedAtUtc,
            teacher.IsActive);
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
