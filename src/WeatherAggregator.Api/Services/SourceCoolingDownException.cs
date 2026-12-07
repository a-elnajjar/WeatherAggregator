namespace WeatherAggregator.Services;

/// <summary>
/// Thrown when a location is in back-off cooldown for a source. Carries the time left before
/// the next lookup is allowed (data-model.md "Cooldown exception").
/// </summary>
public sealed class SourceCoolingDownException : Exception
{
    public SourceCoolingDownException(double remainingSeconds)
        : base("Weather source is cooling down for this location.")
    {
        RemainingSeconds = remainingSeconds;
    }

    /// <summary>Seconds until the next lookup is allowed. Zero or greater.</summary>
    public double RemainingSeconds { get; }
}
