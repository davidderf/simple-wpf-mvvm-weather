using WeatherApp.Core.Models;

namespace WeatherApp.Core.Tests.Models;

public class AppSettingsTests
{
    [Fact]
    public void Default_IsImperialWithNoLocation()
    {
        Assert.Equal(Units.Imperial, AppSettings.Default.Units);
        Assert.Null(AppSettings.Default.LastLocation);
    }
}
