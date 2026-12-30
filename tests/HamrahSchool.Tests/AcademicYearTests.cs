using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;

namespace HamrahSchool.Tests;

public class AcademicYearTests
{
    private static AcademicYear CreateYear()
    {
        return new AcademicYear(
            Guid.NewGuid(),
            "۱۴۰۵",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));
    }

    [Fact]
    public void CreateAcademicYear_ShouldStartAsUpcoming()
    {
        var year = CreateYear();

        Assert.Equal(AcademicYearStatus.Upcoming, year.Status);
        Assert.False(year.IsActive);
        Assert.NotEqual(Guid.Empty, year.Id);
    }

    [Fact]
    public void Activate_ShouldChangeStatusToActive()
    {
        var year = CreateYear();

        year.Activate();

        Assert.Equal(AcademicYearStatus.Active, year.Status);
        Assert.True(year.IsActive);
    }

    [Fact]
    public void Close_ActiveYear_ShouldChangeStatusToClosed()
    {
        var year = CreateYear();
        year.Activate();

        year.Close();

        Assert.Equal(AcademicYearStatus.Closed, year.Status);
        Assert.False(year.IsActive);
    }

    [Fact]
    public void Close_UpcomingYear_ShouldThrowException()
    {
        var year = CreateYear();

        Assert.Throws<InvalidOperationException>(
            () => year.Close());
    }

    [Fact]
    public void Expire_UpcomingYear_ShouldChangeStatusToClosed()
    {
        var year = CreateYear();

        year.Expire();

        Assert.Equal(AcademicYearStatus.Closed, year.Status);
        Assert.False(year.IsActive);
    }

    [Fact]
    public void Expire_ActiveYear_ShouldThrowException()
    {
        var year = CreateYear();
        year.Activate();

        Assert.Throws<InvalidOperationException>(
            () => year.Expire());
    }

    [Fact]
    public void Activate_ClosedYear_ShouldThrowException()
    {
        var year = CreateYear();
        year.Activate();
        year.Close();

        Assert.Throws<InvalidOperationException>(
            () => year.Activate());
    }

    [Fact]
    public void ClosedYear_CannotChangeDates()
    {
        var year = CreateYear();
        year.Activate();
        year.Close();

        Assert.Throws<InvalidOperationException>(
            () => year.ChangeDates(
                new DateOnly(2026, 3, 22),
                new DateOnly(2027, 3, 21)));

        Assert.Throws<InvalidOperationException>(
            () => year.ChangeCalendarDates(
                new DateOnly(2026, 3, 22),
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 2),
                new DateOnly(2026, 10, 10),
                new DateOnly(2026, 11, 1),
                new DateOnly(2026, 11, 5),
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 1, 5),
                new DateOnly(2027, 3, 21)));

        Assert.Equal(new DateOnly(2026, 3, 21), year.StartDate);
        Assert.Equal(new DateOnly(2027, 3, 20), year.ClosureDate);
        Assert.Equal(AcademicYearStatus.Closed, year.Status);
    }

    [Fact]
    public void Supersede_ActiveYear_ShouldChangeStatusToSuperseded()
    {
        var year = CreateYear();
        year.Activate();

        year.Supersede();

        Assert.Equal(
            AcademicYearStatus.Superseded,
            year.Status);

        Assert.False(year.IsActive);
    }

    [Fact]
    public void ContainsDate_ShouldIncludeStartAndClosureDates()
    {
        var year = CreateYear();

        Assert.True(year.ContainsDate(new DateOnly(2026, 3, 21)));
        Assert.True(year.ContainsDate(new DateOnly(2027, 3, 20)));

        Assert.False(year.ContainsDate(new DateOnly(2026, 3, 20)));
        Assert.False(year.ContainsDate(new DateOnly(2027, 3, 21)));
    }
}
