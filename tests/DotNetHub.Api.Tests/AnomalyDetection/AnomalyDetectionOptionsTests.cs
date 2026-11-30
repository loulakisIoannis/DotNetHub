using DotNetHub.Api.AnomalyDetection;

namespace DotNetHub.Api.Tests.AnomalyDetection;

public class AnomalyDetectionOptionsTests
{
    [Theory]
    [InlineData(60, 300, true)]
    [InlineData(5, 10, true)]
    [InlineData(120, 300, false)]
    [InlineData(5, 7, false)]
    [InlineData(0, 300, true)]
    public void IsWindowWholeMultipleOfInterval_ChecksTheRemainder(int intervalSeconds, int windowSeconds, bool expected)
    {
        // Arrange
        var options = new AnomalyDetectionOptions
        {
            Interval = TimeSpan.FromSeconds(intervalSeconds),
            Window = TimeSpan.FromSeconds(windowSeconds),
        };

        // Act
        var result = options.IsWindowWholeMultipleOfInterval();

        // Assert
        Assert.Equal(expected, result);
    }
}
