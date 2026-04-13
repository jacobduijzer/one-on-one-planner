using OneOnOnePlanner.Core;

namespace OneOnOnePlanner.Tests;

public class MemberAvailabilityParserTests
{
    [Fact]
    public void Should_Parse_Availability()
    {
        // ARRANGE
        var path = Path.Combine("TestData", "test-data-01.csv");

        // ACT
        var data = MemberAvailabilityParser.Parse(path);

        // ASSERT
        Assert.NotNull(data);
    }
}