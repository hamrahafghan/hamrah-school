using HamrahSchool.Core.Entities;

namespace HamrahSchool.Tests;

public class SchoolTests
{
    [Fact]
    public void CreateSchool_ShouldSetNameAndBeActive()
    {
        var school = new School(" لیسه آزمایشی ");

        Assert.Equal("لیسه آزمایشی", school.Name);
        Assert.True(school.IsActive);
        Assert.NotEqual(Guid.Empty, school.Id);
    }

    [Fact]
    public void CreateSchool_WithEmptyName_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(() => new School(" "));
    }

    [Fact]
    public void DeactivateSchool_ShouldSetIsActiveToFalse()
    {
        var school = new School("لیسه آزمایشی");

        school.Deactivate();

        Assert.False(school.IsActive);
    }
}
