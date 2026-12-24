namespace HamrahSchool.Core.Entities;

public class GradeSubject
{
    public Guid Id { get; private set; }

    public Guid CurriculumPlanId { get; private set; }

    public Guid SubjectId { get; private set; }

    public int GradeNumber { get; private set; }

    public int WeeklyHours { get; private set; }

    public bool IsActive { get; private set; }

    private GradeSubject()
    {
    }

    public GradeSubject(
        Guid curriculumPlanId,
        Guid subjectId,
        int gradeNumber,
        int weeklyHours)
    {
        if (curriculumPlanId == Guid.Empty)
            throw new ArgumentException("نصاب درسی معتبر نیست.");

        if (subjectId == Guid.Empty)
            throw new ArgumentException("مضمون معتبر نیست.");

        if (gradeNumber < 1 || gradeNumber > 12)
            throw new ArgumentOutOfRangeException(
                nameof(gradeNumber),
                "شماره صنف باید بین ۱ تا ۱۲ باشد."
            );

        if (weeklyHours < 1 || weeklyHours > 40)
            throw new ArgumentOutOfRangeException(
                nameof(weeklyHours),
                "ساعات هفتگی باید بین ۱ تا ۴۰ باشد."
            );

        Id = Guid.NewGuid();
        CurriculumPlanId = curriculumPlanId;
        SubjectId = subjectId;
        GradeNumber = gradeNumber;
        WeeklyHours = weeklyHours;
        IsActive = true;
    }

    public void ChangeWeeklyHours(int weeklyHours)
    {
        if (weeklyHours < 1 || weeklyHours > 40)
            throw new ArgumentOutOfRangeException(
                nameof(weeklyHours),
                "ساعات هفتگی باید بین ۱ تا ۴۰ باشد."
            );

        WeeklyHours = weeklyHours;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
