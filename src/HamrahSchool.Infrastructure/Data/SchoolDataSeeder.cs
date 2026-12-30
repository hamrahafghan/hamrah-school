using HamrahSchool.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.Infrastructure.Data;

public static class SchoolDataSeeder
{
    private const string AcademicYearName = "۱۴۰۵";

    private static readonly (int Number, string Name)[] GradeDefinitions =
    [
        (1, "صنف اول"),
        (2, "صنف دوم"),
        (3, "صنف سوم"),
        (4, "صنف چهارم"),
        (5, "صنف پنجم"),
        (6, "صنف ششم"),
        (7, "صنف هفتم"),
        (8, "صنف هشتم"),
        (9, "صنف نهم"),
        (10, "صنف دهم"),
        (11, "صنف یازدهم"),
        (12, "صنف دوازدهم")
    ];

    private static readonly (string Code, string Name)[] SubjectDefinitions =
    [
        ("ISLAMIC_EDUCATION", "تعلیم اسلامی"),
        ("QURAN", "قرآن کریم"),
        ("DARI", "دری"),
        ("MATHEMATICS", "ریاضی"),
        ("PASHTO", "پښتو"),
        ("ENGLISH", "انگلیسی"),
        ("ARABIC", "عربی"),
        ("SCIENCE", "ساینس"),
        ("PHYSICS", "فزیک"),
        ("CHEMISTRY", "کیمیا"),
        ("BIOLOGY", "بیولوژی"),
        ("GEOLOGY", "جیولوجی"),
        ("SOCIAL_STUDIES", "دروس اجتماعی"),
        ("HISTORY", "تاریخ"),
        ("GEOGRAPHY", "جغرافیه"),
        ("CALLIGRAPHY_DRAWING", "خط/رسم"),
        ("CRAFT", "حرفه"),
        ("COMPUTER", "کمپیوتر")
    ];

    public static async Task SeedAsync(SchoolDbContext db)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        // =====================================================
        // 1. ایجاد صنف‌های اول تا دوازدهم
        // =====================================================

        var existingGrades = await db.Grades
            .Select(g => g.GradeNumber)
            .ToListAsync();

        var existingGradeNumbers = existingGrades.ToHashSet();

        foreach (var definition in GradeDefinitions)
        {
            if (existingGradeNumbers.Contains(definition.Number))
                continue;

            db.Grades.Add(new Grade(
                definition.Number,
                definition.Name
            ));

            existingGradeNumbers.Add(definition.Number);
        }

        await db.SaveChangesAsync();

        // =====================================================
        // 2. ایجاد سال تعلیمی ۱۴۰۵ برای تمام مکاتب فعال
        // =====================================================

        var activeSchools = await db.Schools
            .Where(s => s.IsActive)
            .Select(s => s.Id)
            .ToListAsync();

        var existingAcademicYears = await db.AcademicYears
            .Where(a => activeSchools.Contains(a.SchoolId))
            .Select(a => new
            {
                a.SchoolId,
                a.Name
            })
            .ToListAsync();

        var academicYearKeys = existingAcademicYears
            .Select(a => (a.SchoolId, a.Name))
            .ToHashSet();

        foreach (var schoolId in activeSchools)
        {
            var key = (schoolId, AcademicYearName);

            if (academicYearKeys.Contains(key))
                continue;

            var initialAcademicYear = new AcademicYear(
                schoolId,
                AcademicYearName,
                new DateOnly(2026, 3, 21),
                new DateOnly(2027, 3, 20)
            );

            // سال اولیه مکتب باید فعال باشد.
            initialAcademicYear.Activate();

            db.AcademicYears.Add(initialAcademicYear);

            academicYearKeys.Add(key);
        }

        await db.SaveChangesAsync();

        // =====================================================
        // 3. ثبت مضامین
        // =====================================================

        var subjectsByCode = await db.Subjects
            .ToDictionaryAsync(s => s.Code);

        foreach (var definition in SubjectDefinitions)
        {
            if (subjectsByCode.ContainsKey(definition.Code))
                continue;

            var subject = new Subject(
                definition.Code,
                definition.Name
            );

            db.Subjects.Add(subject);
            subjectsByCode.Add(definition.Code, subject);
        }

        await db.SaveChangesAsync();

        await transaction.CommitAsync();
    }
}
