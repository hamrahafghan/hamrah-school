namespace HamrahSchool.Core.Entities;

public class Grade
{
    public Guid Id { get; private set; }
    public int GradeNumber { get; private set; }
    public string Name { get; private set; } = string.Empty;

    private Grade() { }

    public Grade(int gradeNumber, string name)
    {
        if (gradeNumber < 1 || gradeNumber > 12)
            throw new ArgumentOutOfRangeException(
                nameof(gradeNumber),
                "شماره صنف باید بین ۱ تا ۱۲ باشد."
            );

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام صنف الزامی است.");

        Id = Guid.NewGuid();
        GradeNumber = gradeNumber;
        Name = name.Trim();
    }
}
