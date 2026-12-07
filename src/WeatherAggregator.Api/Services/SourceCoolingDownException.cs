namespace WeatherAggregator.Services;

/// <summary>
/// Thrown when a location is in back-off cooldown for a source, or the whole source is paused after
/// throttling. Carries the time left before the next lookup is allowed (data-model.md "Cooldown exception").
/// </summary>
public sealed class SourceCoolingDownException : Exception
{
    public SourceCoolingDownException(double remainingSeconds)
        : base("Weather source is cooling down.")
    {
        RemainingSeconds = remainingSeconds;
    }

    /// <summary>Seconds until the next lookup is allowed. Zero or greater.</summary>
    public double RemainingSeconds { get; }
}
