using HamrahSchool.Core.Entities;

namespace HamrahSchool.Tests;

public class StudentAnnualDeprivationRecordTests
{
    private static StudentAnnualDeprivationRecord CreateRecord()
    {
        return new StudentAnnualDeprivationRecord(
            Guid.NewGuid(),
            true,
            30,
            20,
            "AF-ATTENDANCE-1",
            "محاسبه آزمایشی بر اساس مقررات ثبت‌شده");
    }

    [Fact]
    public void CreateRecord_WithValidData_ShouldCreateUnfinalizedRecord()
    {
        var enrollmentId = Guid.NewGuid();

        var record = new StudentAnnualDeprivationRecord(
            enrollmentId,
            true,
            30,
            20,
            " AF-ATTENDANCE-1 ",
            " جزئیات محاسبه ");

        Assert.NotEqual(Guid.Empty, record.Id);
        Assert.Equal(enrollmentId, record.StudentEnrollmentId);
        Assert.True(record.IsDeprived);
        Assert.Equal(30, record.TotalAbsenceDays);
        Assert.Equal(20, record.EffectiveAbsenceDays);
        Assert.Equal("AF-ATTENDANCE-1", record.RuleVersion);
        Assert.Equal("جزئیات محاسبه", record.CalculationDetails);
        Assert.NotEqual(default, record.EvaluatedAtUtc);
        Assert.False(record.IsFinalized);
        Assert.Null(record.FinalizedAtUtc);
    }

    [Fact]
    public void CreateRecord_WithEmptyEnrollmentId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentAnnualDeprivationRecord(
                Guid.Empty,
                true,
                30,
                20,
                "RULE-1",
                "جزئیات"));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(10, -1)]
    [InlineData(-1, -1)]
    public void CreateRecord_WithNegativeAbsenceDays_ShouldThrowException(
        int totalAbsenceDays,
        int effectiveAbsenceDays)
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentAnnualDeprivationRecord(
                Guid.NewGuid(),
                true,
                totalAbsenceDays,
                effectiveAbsenceDays,
                "RULE-1",
                "جزئیات"));
    }

    [Fact]
    public void CreateRecord_WithEffectiveAbsenceGreaterThanTotal_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentAnnualDeprivationRecord(
                Guid.NewGuid(),
                true,
                10,
                11,
                "RULE-1",
                "جزئیات"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateRecord_WithMissingRuleVersion_ShouldThrowException(
        string? ruleVersion)
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentAnnualDeprivationRecord(
                Guid.NewGuid(),
                true,
                10,
                5,
                ruleVersion!,
                "جزئیات"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateRecord_WithMissingCalculationDetails_ShouldThrowException(
        string? calculationDetails)
    {
        Assert.Throws<ArgumentException>(() =>
            new StudentAnnualDeprivationRecord(
                Guid.NewGuid(),
                true,
                10,
                5,
                "RULE-1",
                calculationDetails!));
    }

    [Fact]
    public void UpdateEvaluation_BeforeFinalization_ShouldUpdateValues()
    {
        var record = CreateRecord();

        record.UpdateEvaluation(
            false,
            12,
            8,
            "AF-ATTENDANCE-2",
            "نتیجه اصلاح‌شده");

        Assert.False(record.IsDeprived);
        Assert.Equal(12, record.TotalAbsenceDays);
        Assert.Equal(8, record.EffectiveAbsenceDays);
        Assert.Equal("AF-ATTENDANCE-2", record.RuleVersion);
        Assert.Equal("نتیجه اصلاح‌شده", record.CalculationDetails);
    }

    [Fact]
    public void UpdateEvaluation_AfterFinalization_ShouldThrowException()
    {
        var record = CreateRecord();
        record.FinalizeEvaluation();

        Assert.Throws<InvalidOperationException>(() =>
            record.UpdateEvaluation(
                false,
                12,
                8,
                "RULE-2",
                "نتیجه جدید"));
    }

    [Fact]
    public void FinalizeEvaluation_ShouldSetFinalizedStatusAndDate()
    {
        var record = CreateRecord();

        record.FinalizeEvaluation();

        Assert.True(record.IsFinalized);
        Assert.NotNull(record.FinalizedAtUtc);
    }

    [Fact]
    public void FinalizeEvaluation_Twice_ShouldThrowException()
    {
        var record = CreateRecord();
        record.FinalizeEvaluation();

        Assert.Throws<InvalidOperationException>(() =>
            record.FinalizeEvaluation());
    }

    [Fact]
    public void CreateRecord_WithZeroAbsenceDays_ShouldBeValid()
    {
        var record = new StudentAnnualDeprivationRecord(
            Guid.NewGuid(),
            false,
            0,
            0,
            "RULE-1",
            "بدون غیابت");

        Assert.Equal(0, record.TotalAbsenceDays);
        Assert.Equal(0, record.EffectiveAbsenceDays);
        Assert.False(record.IsDeprived);
    }
}
