using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public class SubjectMarkSheet
{
    public Guid Id { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid ClassSectionId { get; private set; }
    public Guid GradeSubjectId { get; private set; }

    public Guid TeacherId { get; private set; }

    public MarkSheetPeriod Period { get; private set; }

    public int WrittenMax { get; private set; }
    public int OralMax { get; private set; }
    public int ClassActivityMax { get; private set; }
    public int HomeworkMax { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private SubjectMarkSheet()
    {
    }

    public SubjectMarkSheet(
        Guid academicYearId,
        Guid classSectionId,
        Guid gradeSubjectId,
        Guid teacherId,
        MarkSheetPeriod period,
        int writtenMax,
        int oralMax,
        int classActivityMax,
        int homeworkMax)
    {
        if (academicYearId == Guid.Empty)
            throw new ArgumentException("سال تعلیمی معتبر نیست.");

        if (classSectionId == Guid.Empty)
            throw new ArgumentException("بخش صنف معتبر نیست.");

        if (gradeSubjectId == Guid.Empty)
            throw new ArgumentException("مضمون صنف معتبر نیست.");

        if (teacherId == Guid.Empty)
            throw new ArgumentException("استاد ترتیب‌کننده شقه معتبر نیست.");

        if (!Enum.IsDefined(period))
            throw new ArgumentException("دوره شقه معتبر نیست.");

        ValidateMaximum(writtenMax, nameof(writtenMax));
        ValidateMaximum(oralMax, nameof(oralMax));
        ValidateMaximum(classActivityMax, nameof(classActivityMax));
        ValidateMaximum(homeworkMax, nameof(homeworkMax));

        int expectedTotal = period switch
        {
            MarkSheetPeriod.MidYear => 40,
            MarkSheetPeriod.Annual => 60,
            _ => throw new ArgumentException("دوره شقه معتبر نیست.")
        };

        int actualTotal =
            writtenMax +
            oralMax +
            classActivityMax +
            homeworkMax;

        if (actualTotal != expectedTotal)
        {
            throw new ArgumentException(
                $"مجموع سقف نمرات باید دقیقاً {expectedTotal} باشد.");
        }

        Id = Guid.NewGuid();

        AcademicYearId = academicYearId;
        ClassSectionId = classSectionId;
        GradeSubjectId = gradeSubjectId;
        TeacherId = teacherId;

        Period = period;

        WrittenMax = writtenMax;
        OralMax = oralMax;
        ClassActivityMax = classActivityMax;
        HomeworkMax = homeworkMax;

        CreatedAtUtc = DateTime.UtcNow;
    }

    private static void ValidateMaximum(
        int value,
        string parameterName)
    {
        if (value < 0 || value > 60)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "سقف نمره هر بخش باید بین صفر و ۶۰ باشد.");
        }
    }

    public int GetTotalMaximum()
    {
        return WrittenMax +
               OralMax +
               ClassActivityMax +
               HomeworkMax;
    }
}
