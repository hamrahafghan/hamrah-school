namespace HamrahSchool.Core.ValueObjects;

public sealed class TimetableSolutionValidationResult : TimetableValidationResult
{
    public TimetableSolutionValidationResult(IEnumerable<string> errors)
        : base(errors)
    {
    }
}
