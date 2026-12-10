using WeatherApp.Core.Models;

namespace WeatherApp.Core.Tests.Models;

public class LocationTests
{
    [Theory]
    [InlineData("Washington", "United States", "Seattle, Washington, United States")]
    [InlineData(null, "Monaco", "Seattle, Monaco")]
    [InlineData("", "Monaco", "Seattle, Monaco")]
    [InlineData("Washington", null, "Seattle, Washington")]
    [InlineData(null, null, "Seattle")]
    public void FullName_JoinsTheParts_LeavingOutMissingOnes(string? region, string? country, string expected)
    {
        var location = new Location("Seattle", region, country, 47.6, -122.3);

        Assert.Equal(expected, location.FullName);
    }

    [Theory]
    [InlineData("Washington", "United States", "Washington, United States")]
    [InlineData(null, "Monaco", "Monaco")]
    [InlineData("Washington", "", "Washington")]
    [InlineData(null, null, null)]
    [InlineData("", "", null)]
    public void RegionAndCountry_JoinsTheParts_OrIsNullWhenBothAreMissing(string? region, string? country, string? expected)
    {
        var location = new Location("Seattle", region, country, 47.6, -122.3);

        Assert.Equal(expected, location.RegionAndCountry);
    }
}
