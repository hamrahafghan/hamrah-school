namespace HamrahSchool.Core.ValueObjects;

public class TimetableValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public IReadOnlyList<string> Errors { get; }

    public TimetableValidationResult(IEnumerable<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = Array.AsReadOnly(errors.ToArray());
    }

    public static TimetableValidationResult Valid() => new([]);
}
