using System.ComponentModel.DataAnnotations;
using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Search;

namespace DotNetHub.Api.Tests.Search;

public class SearchRequestTests
{
    [Fact]
    public void Validate_OnlyQuerySet_PassesWithDefaults()
    {
        // Arrange
        var request = new SearchRequest { Query = "redis" };

        // Act
        var errors = Validate(request);

        // Assert
        Assert.Empty(errors);
        Assert.Equal(SearchSort.Relevance, request.Sort);
        Assert.Equal(1, request.Page);
        Assert.Equal(20, request.PageSize);
    }

    [Theory]
    [InlineData("", 1, 20, "Query")]
    [InlineData("   ", 1, 20, "Query")]
    [InlineData("redis", 0, 20, "Page")]
    [InlineData("redis", 1001, 20, "Page")]
    [InlineData("redis", 1, 0, "PageSize")]
    [InlineData("redis", 1, 51, "PageSize")]
    public void Validate_InvalidValue_FailsOnThatField(string query, int page, int pageSize, string field)
    {
        // Arrange
        var request = new SearchRequest { Query = query, Page = page, PageSize = pageSize };

        // Act
        var errors = Validate(request);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(new[] { field }, error.MemberNames);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Validate_QueryLength_AllowsUpTo100Chars(int length, bool isValid)
    {
        // Arrange
        var request = new SearchRequest { Query = new string('a', length) };

        // Act
        var errors = Validate(request);

        // Assert
        Assert.Equal(isValid, errors.Count == 0);
    }

    // With validateAllProperties: false, only [Required] would be checked, not [Range] or [StringLength].
    private static List<ValidationResult> Validate(SearchRequest request)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true);
        return errors;
    }
}
