using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public class AcademicCalendarTemplate
{
    public Guid Id { get; private set; }

    // null یعنی الگوی عمومی؛ مقدار مشخص یعنی الگوی اختصاصی مکتب
    public Guid? SchoolId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ClimateZone ClimateZone { get; private set; }

    public int TeachingEndOffset { get; private set; }

    public int OrdinaryExamStartOffset { get; private set; }

    public int OrdinaryExamEndOffset { get; private set; }

    public int ResultsEntryOffset { get; private set; }

    public int ResultsApprovalOffset { get; private set; }

    public int ConditionalExamStartOffset { get; private set; }

    public int ConditionalExamEndOffset { get; private set; }

    public int ClosureOffset { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private AcademicCalendarTemplate()
    {
    }

    public AcademicCalendarTemplate(
        string name,
        ClimateZone climateZone,
        int teachingEndOffset,
        int ordinaryExamStartOffset,
        int ordinaryExamEndOffset,
        int resultsEntryOffset,
        int resultsApprovalOffset,
        int conditionalExamStartOffset,
        int conditionalExamEndOffset,
        int closureOffset,
        Guid? schoolId = null)
    {
        Id = Guid.NewGuid();
        CreatedAtUtc = DateTime.UtcNow;
        SchoolId = schoolId;

        SetDetails(
            name,
            climateZone,
            teachingEndOffset,
            ordinaryExamStartOffset,
            ordinaryExamEndOffset,
            resultsEntryOffset,
            resultsApprovalOffset,
            conditionalExamStartOffset,
            conditionalExamEndOffset,
            closureOffset);

        IsActive = true;
    }

    public void UpdateDetails(
        string name,
        ClimateZone climateZone,
        int teachingEndOffset,
        int ordinaryExamStartOffset,
        int ordinaryExamEndOffset,
        int resultsEntryOffset,
        int resultsApprovalOffset,
        int conditionalExamStartOffset,
        int conditionalExamEndOffset,
        int closureOffset)
    {
        SetDetails(
            name,
            climateZone,
            teachingEndOffset,
            ordinaryExamStartOffset,
            ordinaryExamEndOffset,
            resultsEntryOffset,
            resultsApprovalOffset,
            conditionalExamStartOffset,
            conditionalExamEndOffset,
            closureOffset);
    }

    private void SetDetails(
        string name,
        ClimateZone climateZone,
        int teachingEndOffset,
        int ordinaryExamStartOffset,
        int ordinaryExamEndOffset,
        int resultsEntryOffset,
        int resultsApprovalOffset,
        int conditionalExamStartOffset,
        int conditionalExamEndOffset,
        int closureOffset)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام الگوی تقویم الزامی است.");

        if (name.Trim().Length > 100)
            throw new ArgumentException(
                "نام الگوی تقویم نمی‌تواند بیشتر از ۱۰۰ حرف باشد.");

        if (!Enum.IsDefined(climateZone))
            throw new ArgumentException("منطقه تعلیمی معتبر نیست.");

        ValidateOffset(teachingEndOffset, nameof(teachingEndOffset));
        ValidateOffset(ordinaryExamStartOffset, nameof(ordinaryExamStartOffset));
        ValidateOffset(ordinaryExamEndOffset, nameof(ordinaryExamEndOffset));
        ValidateOffset(resultsEntryOffset, nameof(resultsEntryOffset));
        ValidateOffset(resultsApprovalOffset, nameof(resultsApprovalOffset));
        ValidateOffset(conditionalExamStartOffset, nameof(conditionalExamStartOffset));
        ValidateOffset(conditionalExamEndOffset, nameof(conditionalExamEndOffset));
        ValidateOffset(closureOffset, nameof(closureOffset));

        Name = name.Trim();
        ClimateZone = climateZone;

        TeachingEndOffset = teachingEndOffset;
        OrdinaryExamStartOffset = ordinaryExamStartOffset;
        OrdinaryExamEndOffset = ordinaryExamEndOffset;
        ResultsEntryOffset = resultsEntryOffset;
        ResultsApprovalOffset = resultsApprovalOffset;
        ConditionalExamStartOffset = conditionalExamStartOffset;
        ConditionalExamEndOffset = conditionalExamEndOffset;
        ClosureOffset = closureOffset;
    }

    private static void ValidateOffset(int value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentException(
                "فاصله تاریخ در الگوی تقویم نمی‌تواند منفی باشد.",
                parameterName);
        }
    }

    public void Activate()
    {
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}