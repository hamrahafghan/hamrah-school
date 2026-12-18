using HamrahSchool.API.Contracts.TeacherEducations;
using HamrahSchool.Core.Entities;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public class TeacherEducationService
{
    private readonly SchoolDbContext _db;

    public TeacherEducationService(SchoolDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<TeacherEducationResponse>> GetListAsync(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        await EnsureTeacherExistsAsync(
            schoolId,
            teacherId,
            cancellationToken);

        return await _db.TeacherEducations
            .AsNoTracking()
            .Where(e => e.TeacherId == teacherId)
            .OrderByDescending(e => e.GraduationYear)
            .ThenBy(e => e.CreatedAtUtc)
            .Select(e => new TeacherEducationResponse(
                e.Id,
                e.TeacherId,
                e.Degree,
                e.FieldOfStudy,
                e.InstitutionName,
                e.GraduationYear,
                e.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<TeacherEducationResponse?> GetByIdAsync(
        Guid schoolId,
        Guid teacherId,
        Guid educationId,
        CancellationToken cancellationToken = default)
    {
        var teacherExists = await _db.Teachers.AnyAsync(
            t => t.Id == teacherId && t.SchoolId == schoolId,
            cancellationToken);

        if (!teacherExists)
            return null;

        var education = await _db.TeacherEducations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.Id == educationId && e.TeacherId == teacherId,
                cancellationToken);

        return education == null ? null : ToResponse(education);
    }

    public async Task<TeacherEducationResponse> CreateAsync(
        Guid schoolId,
        Guid teacherId,
        CreateTeacherEducationRequest request,
        CancellationToken cancellationToken = default)
    {
        await EnsureTeacherExistsAsync(
            schoolId,
            teacherId,
            cancellationToken);

        var education = new TeacherEducation(
            teacherId,
            request.Degree,
            request.FieldOfStudy,
            request.InstitutionName,
            request.GraduationYear);

        _db.TeacherEducations.Add(education);

        await _db.SaveChangesAsync(cancellationToken);

        return ToResponse(education);
    }

    public async Task<TeacherEducationResponse?> UpdateAsync(
        Guid schoolId,
        Guid teacherId,
        Guid educationId,
        UpdateTeacherEducationRequest request,
        CancellationToken cancellationToken = default)
    {
        var teacherExists = await _db.Teachers.AnyAsync(
            t => t.Id == teacherId && t.SchoolId == schoolId,
            cancellationToken);

        if (!teacherExists)
            return null;

        var education = await _db.TeacherEducations.FirstOrDefaultAsync(
            e => e.Id == educationId && e.TeacherId == teacherId,
            cancellationToken);

        if (education == null)
            return null;

        education.UpdateDetails(
            request.Degree,
            request.FieldOfStudy,
            request.InstitutionName,
            request.GraduationYear);

        await _db.SaveChangesAsync(cancellationToken);

        return ToResponse(education);
    }

    private async Task EnsureTeacherExistsAsync(
        Guid schoolId,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب معتبر نیست.");

        if (teacherId == Guid.Empty)
            throw new ArgumentException("شناسه استاد معتبر نیست.");

        var exists = await _db.Teachers.AnyAsync(
            t => t.Id == teacherId && t.SchoolId == schoolId,
            cancellationToken);

        if (!exists)
            throw new KeyNotFoundException(
                "استاد موردنظر در این مکتب پیدا نشد.");
    }

    private static TeacherEducationResponse ToResponse(
        TeacherEducation education)
    {
        return new TeacherEducationResponse(
            education.Id,
            education.TeacherId,
            education.Degree,
            education.FieldOfStudy,
            education.InstitutionName,
            education.GraduationYear,
            education.CreatedAtUtc);
    }
}
