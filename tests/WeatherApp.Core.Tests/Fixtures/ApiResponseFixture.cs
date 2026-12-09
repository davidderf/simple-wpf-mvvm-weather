namespace WeatherApp.Core.Tests.Fixtures;

/// <summary>Reads the captured Open-Meteo responses that are copied next to the test assembly.</summary>
public static class ApiResponseFixture
{
    public static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
}
