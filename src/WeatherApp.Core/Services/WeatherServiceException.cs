namespace WeatherApp.Core.Services;

/// <summary>
/// A weather or geocoding request failed. <see cref="Exception.Message"/> is written for the user.
/// </summary>
public sealed class WeatherServiceException(string message, Exception? innerException = null)
    : Exception(message, innerException);
