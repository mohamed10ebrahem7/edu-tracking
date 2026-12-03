using EduTracking.Domain.Common;
using EduTracking.Domain.Identity;

namespace EduTracking.UnitTests;

public class SearchTextTests
{
    [Theory]
    [InlineData("أحمد", "احمد")]
    [InlineData("إيمان", "ايمان")]
    [InlineData("آمنة", "امنه")]
    [InlineData("فاطمة", "فاطمه")]
    [InlineData("مصطفى", "مصطفي")]
    [InlineData("مُحَمَّد", "محمد")]
    [InlineData("محـــمد", "محمد")]
    [InlineData("لؤي", "لوي")]
    [InlineData("هانئ", "هاني")]
    [InlineData("  Sara   ALI ", "sara ali")]
    [InlineData("فصل ٧", "فصل 7")]
    [InlineData(null, "")]
    public void Folds_spelling_variants(string? text, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(text));

    [Fact]
    public void Ways_of_writing_one_name_fold_to_the_same_text() =>
        Assert.Equal(SearchText.Normalize("أحمد مصطفى"), SearchText.Normalize("احمد مصطفي"));

    [Fact]
    public void Setting_the_full_name_keeps_the_search_name_in_step()
    {
        var user = new ApplicationUser { FullName = "فاطمة الزهراء" };
        Assert.Equal("فاطمه الزهراء", user.SearchName);

        user.FullName = "Sara Ali";
        Assert.Equal("sara ali", user.SearchName);
    }
}
