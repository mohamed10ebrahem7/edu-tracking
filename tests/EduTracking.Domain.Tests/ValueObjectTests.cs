using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;

namespace EduTracking.Domain.Tests;

public class ValueObjectTests
{
    [Fact]
    public void Email_is_normalised_and_compared_by_value() =>
        Assert.Equal(Email.Create("ada@example.com"), Email.Create("  Ada@Example.COM "));

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("Ada <ada@example.com>")]
    public void Email_rejects_invalid_input(string value) =>
        Assert.Throws<DomainException>(() => Email.Create(value));

    [Fact]
    public void PersonName_trims_and_requires_both_parts()
    {
        Assert.Equal("Ada Lovelace", PersonName.Create(" Ada ", "Lovelace ").FullName);
        Assert.Throws<DomainException>(() => PersonName.Create("Ada", " "));
    }

    [Theory]
    [InlineData("cs-101", "CS-101")]
    [InlineData("MATH201", "MATH201")]
    public void CourseCode_is_upper_cased(string input, string expected) =>
        Assert.Equal(expected, CourseCode.Create(input).Value);

    [Theory]
    [InlineData("CS 101")]
    [InlineData("-CS")]
    [InlineData("CS--1")]
    public void CourseCode_rejects_invalid_format(string input) =>
        Assert.Throws<DomainException>(() => CourseCode.Create(input));

    [Theory]
    [InlineData(95, "A", true)]
    [InlineData(80, "B", true)]
    [InlineData(70, "C", true)]
    [InlineData(60, "D", true)]
    [InlineData(59.99, "F", false)]
    public void Grade_maps_score_to_letter(decimal score, string letter, bool passing)
    {
        var grade = Grade.Create(score);
        Assert.Equal(letter, grade.Letter);
        Assert.Equal(passing, grade.IsPassing);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    public void Grade_rejects_out_of_range_scores(decimal score) =>
        Assert.Throws<DomainException>(() => Grade.Create(score));
}
