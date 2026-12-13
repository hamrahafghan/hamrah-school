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

    // هر آرایه ساعات صنف‌های اول تا دوازدهم را نشان می‌دهد.
    // صفر یعنی در فورم برای آن صنف ساعتی تعیین نشده است.
    private static readonly (
        string Code,
        int[] Hours
    )[] CurriculumHours =
    [
        ("ISLAMIC_EDUCATION",
            [5, 5, 5, 4, 4, 4, 3, 3, 3, 3, 4, 1]),

        ("QURAN",
            [5, 5, 5, 5, 5, 5, 3, 3, 3, 0, 0, 0]),

        ("DARI",
            [6, 6, 6, 4, 4, 4, 3, 3, 3, 3, 3, 3]),

        ("MATHEMATICS",
            [5, 5, 5, 5, 5, 5, 5, 5, 5, 6, 6, 6]),

        ("PASHTO",
            [0, 0, 0, 3, 3, 3, 3, 3, 3, 2, 2, 2]),

        ("ENGLISH",
            [0, 0, 0, 2, 2, 2, 2, 2, 2, 2, 2, 2]),

        ("ARABIC",
            [0, 0, 0, 0, 0, 0, 3, 3, 3, 0, 0, 0]),

        ("SCIENCE",
            [0, 0, 0, 2, 2, 2, 0, 0, 0, 0, 0, 0]),

        ("PHYSICS",
            [0, 0, 0, 0, 0, 0, 3, 3, 3, 3, 3, 3]),

        ("CHEMISTRY",
            [0, 0, 0, 0, 0, 0, 3, 3, 3, 3, 3, 3]),

        ("BIOLOGY",
            [0, 0, 0, 0, 0, 0, 2, 2, 2, 2, 3, 3]),

        ("GEOLOGY",
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0]),

        ("SOCIAL_STUDIES",
            [0, 0, 0, 2, 2, 2, 0, 0, 0, 0, 0, 0]),

        ("HISTORY",
            [0, 0, 0, 0, 0, 0, 2, 2, 2, 2, 2, 2]),

        ("GEOGRAPHY",
            [0, 0, 0, 0, 0, 0, 2, 2, 2, 2, 2, 2]),

        ("CALLIGRAPHY_DRAWING",
            [2, 2, 2, 2, 2, 2, 0, 0, 0, 0, 0, 0]),

        ("CRAFT",
            [0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0]),

        ("COMPUTER",
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 2, 2])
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

        // =====================================================
        // 4. ایجاد نصاب درسی سال ۱۴۰۵
        // =====================================================

        var curriculum = await db.CurriculumPlans
            .FirstOrDefaultAsync(c =>
                c.EffectiveFromAcademicYear == AcademicYearName);

        if (curriculum is null)
        {
            curriculum = new CurriculumPlan(
                "نصاب درسی مکاتب",
                AcademicYearName
            );

            db.CurriculumPlans.Add(curriculum);
            await db.SaveChangesAsync();
        }

        // =====================================================
        // 5. ایجاد ارتباط مضامین با صنف‌ها و ساعات درسی
        // =====================================================

        var existingEntries = await db.GradeSubjects
            .Where(gs => gs.CurriculumPlanId == curriculum.Id)
            .Select(gs => new
            {
                gs.SubjectId,
                gs.GradeNumber
            })
            .ToListAsync();

        var existingKeys = existingEntries
            .Select(x => (x.SubjectId, x.GradeNumber))
            .ToHashSet();

        foreach (var curriculumSubject in CurriculumHours)
        {
            var subject = subjectsByCode[curriculumSubject.Code];

            for (var index = 0; index < 12; index++)
            {
                var weeklyHours = curriculumSubject.Hours[index];

                if (weeklyHours == 0)
                    continue;

                var gradeNumber = index + 1;
                var key = (subject.Id, gradeNumber);

                if (existingKeys.Contains(key))
                    continue;

                db.GradeSubjects.Add(new GradeSubject(
                    curriculum.Id,
                    subject.Id,
                    gradeNumber,
                    weeklyHours
                ));

                existingKeys.Add(key);
            }
        }

        await db.SaveChangesAsync();

        await transaction.CommitAsync();
    }
}