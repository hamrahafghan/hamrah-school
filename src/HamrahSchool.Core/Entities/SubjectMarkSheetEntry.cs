namespace HamrahSchool.Core.Entities;

public class SubjectMarkSheetEntry
{
    public Guid Id { get; private set; }

    public Guid SubjectMarkSheetId { get; private set; }

    // برای اطمینان از تعلق ردیف به همان سال تعلیمی
    public Guid AcademicYearId { get; private set; }

    // تصویر ثابت شعبه در زمان ایجاد شقه
    public Guid ClassSectionId { get; private set; }

    public Guid StudentEnrollmentId { get; private set; }

    public int WrittenMark { get; private set; }

    public int OralMark { get; private set; }

    public int ClassActivityMark { get; private set; }

    public int HomeworkMark { get; private set; }

    private SubjectMarkSheetEntry()
    {
    }

    public SubjectMarkSheetEntry(
        SubjectMarkSheet markSheet,
        Guid studentEnrollmentId)
    {
        ArgumentNullException.ThrowIfNull(markSheet);

        if (studentEnrollmentId == Guid.Empty)
            throw new ArgumentException("ثبت‌نام شاگرد معتبر نیست.");

        Id = Guid.NewGuid();

        SubjectMarkSheetId = markSheet.Id;
        AcademicYearId = markSheet.AcademicYearId;
        ClassSectionId = markSheet.ClassSectionId;
        StudentEnrollmentId = studentEnrollmentId;

        // نمرات اولیه صفر هستند.
        WrittenMark = 0;
        OralMark = 0;
        ClassActivityMark = 0;
        HomeworkMark = 0;
    }

    public void UpdateMarks(
        SubjectMarkSheet markSheet,
        int writtenMark,
        int oralMark,
        int classActivityMark,
        int homeworkMark)
    {
        ArgumentNullException.ThrowIfNull(markSheet);

        if (markSheet.Id != SubjectMarkSheetId)
        {
            throw new InvalidOperationException(
                "این ردیف متعلق به شقه دیگری است."
            );
        }

        ValidateMark(writtenMark, markSheet.WrittenMax, nameof(writtenMark));
        ValidateMark(oralMark, markSheet.OralMax, nameof(oralMark));

        ValidateMark(
            classActivityMark,
            markSheet.ClassActivityMax,
            nameof(classActivityMark)
        );

        ValidateMark(
            homeworkMark,
            markSheet.HomeworkMax,
            nameof(homeworkMark)
        );

        WrittenMark = writtenMark;
        OralMark = oralMark;
        ClassActivityMark = classActivityMark;
        HomeworkMark = homeworkMark;
    }

    public int GetTotalMark()
    {
        return WrittenMark +
               OralMark +
               ClassActivityMark +
               HomeworkMark;
    }

    private static void ValidateMark(
        int mark,
        int maximum,
        string parameterName)
    {
        if (mark < 0 || mark > maximum)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                $"نمره باید بین صفر و {maximum} باشد."
            );
        }
    }
}
