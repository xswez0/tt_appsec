namespace Claims.Tests;

// Security and functional regression tests for MYT-3108.
public class MyTests
{
    private static ClaimsRepository Repo() => new(Db.CreateSeeded());

    [Theory]
    [InlineData("amount, (SELECT name FROM members)")]
    [InlineData("amount;DROP TABLE claims")]
    [InlineData("submitted_at")]
    [InlineData("member_id")]
    public void Search_DisallowedOrInjectedSortBy_ThrowsArgumentException(string maliciousSortBy)
    {
        Assert.Throws<ArgumentException>(() => Repo().Search(1, "City Pharmacy", maliciousSortBy, "asc"));
    }

    [Fact]
    public void Search_InvalidSortDir_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Repo().Search(1, "City Pharmacy", "amount", "asc; DROP TABLE claims"));
    }

    [Fact]
    public void Search_SubstringCaseInsensitive_ReturnsMatchingMemberClaimsOnly()
    {
        var ids = Repo().Search(1, "dental", "date", "asc").Select(c => c.Id).ToArray();
        Assert.Equal(new long[] { 101, 103 }, ids);
    }

    [Fact]
    public void Search_ProviderWithApostrophe_FindsMatchingClaim()
    {
        var ids = Repo().Search(1, "O'Brien").Select(c => c.Id).ToArray();
        Assert.Equal(new long[] { 102 }, ids);
    }

    [Fact]
    public void Search_LiteralPercentSign_DoesNotActAsLikeWildcard()
    {
        var ids = Repo().Search(1, "100%").Select(c => c.Id).ToArray();
        Assert.Equal(new long[] { 104 }, ids);
    }
}
