namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>A clock that always shows the same moment, so the time a usage figure was read can be asserted exactly.</summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    /// <summary>The moment the clock shows.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>Initializes the clock.</summary>
    /// <param name="now">The moment it shows.</param>
    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <summary>Gets the moment the clock shows.</summary>
    /// <returns>The fixed moment.</returns>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
