namespace WeatherApp.Core.Tests.Fakes;

/// <summary>
/// Stands in for a UI thread that is blocked, for example waiting for a save at exit:
/// work posted back to it never runs.
/// </summary>
public sealed class BlockedSynchronizationContext : SynchronizationContext
{
    public override void Post(SendOrPostCallback callback, object? state)
    {
        // Dropped: a blocked thread never gets to it.
    }

    public override void Send(SendOrPostCallback callback, object? state) =>
        throw new InvalidOperationException("The thread is blocked.");
}
