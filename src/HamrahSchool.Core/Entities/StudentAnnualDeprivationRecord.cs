namespace HamrahSchool.Core.Entities;

/// <summary>
/// سابقه ارزیابی محرومیت شاگرد در یک سال تعلیمی.
/// هر ثبت‌نام فقط یک سابقه سالانه دارد.
/// </summary>
public sealed class StudentAnnualDeprivationRecord
{
    public Guid Id { get; private set; }

    public Guid StudentEnrollmentId { get; private set; }

    public bool IsDeprived { get; private set; }

    public int TotalAbsenceDays { get; private set; }

    public int EffectiveAbsenceDays { get; private set; }

    public string RuleVersion { get; private set; } = string.Empty;

    public string CalculationDetails { get; private set; } = string.Empty;

    public DateTime EvaluatedAtUtc { get; private set; }

    public bool IsFinalized { get; private set; }

    public DateTime? FinalizedAtUtc { get; private set; }

    private StudentAnnualDeprivationRecord()
    {
    }

    public StudentAnnualDeprivationRecord(
        Guid studentEnrollmentId,
        bool isDeprived,
        int totalAbsenceDays,
        int effectiveAbsenceDays,
        string ruleVersion,
        string calculationDetails)
    {
        Validate(
            studentEnrollmentId,
            totalAbsenceDays,
            effectiveAbsenceDays,
            ruleVersion,
            calculationDetails);

        Id = Guid.NewGuid();
        StudentEnrollmentId = studentEnrollmentId;
        IsDeprived = isDeprived;
        TotalAbsenceDays = totalAbsenceDays;
        EffectiveAbsenceDays = effectiveAbsenceDays;
        RuleVersion = ruleVersion.Trim();
        CalculationDetails = calculationDetails.Trim();
        EvaluatedAtUtc = DateTime.UtcNow;
        IsFinalized = false;
    }

    /// <summary>
    /// اصلاح نتیجه ارزیابی تا پیش از قطعی‌شدن آن.
    /// </summary>
    public void UpdateEvaluation(
        bool isDeprived,
        int totalAbsenceDays,
        int effectiveAbsenceDays,
        string ruleVersion,
        string calculationDetails)
    {
        if (IsFinalized)
        {
            throw new InvalidOperationException(
                "نتیجه قطعی محرومیت قابل تغییر نیست.");
        }

        Validate(
            StudentEnrollmentId,
            totalAbsenceDays,
            effectiveAbsenceDays,
            ruleVersion,
            calculationDetails);

        IsDeprived = isDeprived;
        TotalAbsenceDays = totalAbsenceDays;
        EffectiveAbsenceDays = effectiveAbsenceDays;
        RuleVersion = ruleVersion.Trim();
        CalculationDetails = calculationDetails.Trim();
        EvaluatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// قطعی‌کردن نتیجه ارزیابی سالانه.
    /// </summary>
    public void FinalizeEvaluation()
    {
        if (IsFinalized)
        {
            throw new InvalidOperationException(
                "نتیجه این سال قبلاً قطعی شده است.");
        }

        IsFinalized = true;
        FinalizedAtUtc = DateTime.UtcNow;
    }

    private static void Validate(
        Guid studentEnrollmentId,
        int totalAbsenceDays,
        int effectiveAbsenceDays,
        string ruleVersion,
        string calculationDetails)
    {
        if (studentEnrollmentId == Guid.Empty)
            throw new ArgumentException("ثبت‌نام شاگرد معتبر نیست.");

        if (totalAbsenceDays < 0)
            throw new ArgumentException("مجموع روزهای غیابت نمی‌تواند منفی باشد.");

        if (effectiveAbsenceDays < 0)
            throw new ArgumentException("غیابت مؤثر نمی‌تواند منفی باشد.");

        if (effectiveAbsenceDays > totalAbsenceDays)
        {
            throw new ArgumentException(
                "غیابت مؤثر نمی‌تواند بیشتر از مجموع غیابت باشد.");
        }

        if (string.IsNullOrWhiteSpace(ruleVersion))
            throw new ArgumentException("نسخه مقررات الزامی است.");

        if (ruleVersion.Trim().Length > 50)
            throw new ArgumentException("نسخه مقررات بیش از حد طولانی است.");

        if (string.IsNullOrWhiteSpace(calculationDetails))
            throw new ArgumentException("جزئیات محاسبه الزامی است.");

        if (calculationDetails.Trim().Length > 2000)
            throw new ArgumentException("جزئیات محاسبه بیش از حد طولانی است.");
    }
}
