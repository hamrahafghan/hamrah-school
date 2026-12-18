using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;

namespace HamrahSchool.Tests;

public class SubjectMarkSheetTests
{
    private static SubjectMarkSheet CreateMidYearSheet()
    {
        return new SubjectMarkSheet(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            MarkSheetPeriod.MidYear,
            20, 10, 5, 5);
    }

    private static SubjectMarkSheet CreateAnnualSheet()
    {
        return new SubjectMarkSheet(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            MarkSheetPeriod.Annual,
            30, 15, 10, 5);
    }

    [Fact]
    public void CreateMidYearSheet_WithValidMaximums_ShouldSucceed()
    {
        var sheet = CreateMidYearSheet();

        Assert.NotEqual(Guid.Empty, sheet.Id);
        Assert.Equal(MarkSheetPeriod.MidYear, sheet.Period);
        Assert.Equal(40, sheet.GetTotalMaximum());
    }

    [Fact]
    public void CreateAnnualSheet_WithValidMaximums_ShouldSucceed()
    {
        var sheet = CreateAnnualSheet();

        Assert.Equal(MarkSheetPeriod.Annual, sheet.Period);
        Assert.Equal(60, sheet.GetTotalMaximum());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    [InlineData(100)]
    public void CreateSheet_WithInvalidMaximum_ShouldThrowException(
        int maximum)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SubjectMarkSheet(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                MarkSheetPeriod.MidYear,
                maximum, 10, 5, 5));
    }

    [Fact]
    public void CreateMidYearSheet_WithWrongTotal_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubjectMarkSheet(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                MarkSheetPeriod.MidYear,
                20, 10, 5, 4));
    }

    [Fact]
    public void CreateAnnualSheet_WithWrongTotal_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubjectMarkSheet(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                MarkSheetPeriod.Annual,
                30, 15, 10, 4));
    }

    [Fact]
    public void CreateSheet_WithEmptyTeacherId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubjectMarkSheet(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty,
                MarkSheetPeriod.MidYear,
                20, 10, 5, 5));
    }

    [Fact]
    public void CreateSheet_WithInvalidPeriod_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubjectMarkSheet(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                (MarkSheetPeriod)99,
                20, 10, 5, 5));
    }
}

public class SubjectMarkSheetEntryTests
{
    private static SubjectMarkSheet CreateSheet()
    {
        return new SubjectMarkSheet(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            MarkSheetPeriod.MidYear,
            20, 10, 5, 5);
    }

    [Fact]
    public void CreateEntry_ShouldInitializeMarksAsZero()
    {
        var sheet = CreateSheet();

        var entry = new SubjectMarkSheetEntry(
            sheet,
            Guid.NewGuid());

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(sheet.Id, entry.SubjectMarkSheetId);
        Assert.Equal(sheet.AcademicYearId, entry.AcademicYearId);
        Assert.Equal(sheet.ClassSectionId, entry.ClassSectionId);

        Assert.Equal(0, entry.WrittenMark);
        Assert.Equal(0, entry.OralMark);
        Assert.Equal(0, entry.ClassActivityMark);
        Assert.Equal(0, entry.HomeworkMark);
        Assert.Equal(0, entry.GetTotalMark());
    }

    [Fact]
    public void UpdateMarks_WithValidValues_ShouldSaveMarks()
    {
        var sheet = CreateSheet();
        var entry = new SubjectMarkSheetEntry(
            sheet,
            Guid.NewGuid());

        entry.UpdateMarks(sheet, 18, 9, 4, 5);

        Assert.Equal(18, entry.WrittenMark);
        Assert.Equal(9, entry.OralMark);
        Assert.Equal(4, entry.ClassActivityMark);
        Assert.Equal(5, entry.HomeworkMark);
        Assert.Equal(36, entry.GetTotalMark());
    }

    [Theory]
    [InlineData(-1, 0, 0, 0)]
    [InlineData(21, 0, 0, 0)]
    [InlineData(0, -1, 0, 0)]
    [InlineData(0, 11, 0, 0)]
    [InlineData(0, 0, -1, 0)]
    [InlineData(0, 0, 6, 0)]
    [InlineData(0, 0, 0, -1)]
    [InlineData(0, 0, 0, 6)]
    public void UpdateMarks_WithInvalidValue_ShouldThrowException(
        int written,
        int oral,
        int activity,
        int homework)
    {
        var sheet = CreateSheet();
        var entry = new SubjectMarkSheetEntry(
            sheet,
            Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            entry.UpdateMarks(
                sheet,
                written,
                oral,
                activity,
                homework));
    }

    [Fact]
    public void UpdateMarks_WithDifferentSheet_ShouldThrowException()
    {
        var sheet1 = CreateSheet();
        var sheet2 = CreateSheet();

        var entry = new SubjectMarkSheetEntry(
            sheet1,
            Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() =>
            entry.UpdateMarks(sheet2, 10, 5, 2, 3));
    }

    [Fact]
    public void CreateEntry_WithEmptyEnrollmentId_ShouldThrowException()
    {
        var sheet = CreateSheet();

        Assert.Throws<ArgumentException>(() =>
            new SubjectMarkSheetEntry(sheet, Guid.Empty));
    }

    [Fact]
    public void CreateEntry_WithNullSheet_ShouldThrowException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new SubjectMarkSheetEntry(null!, Guid.NewGuid()));
    }
}
