using System.ComponentModel.DataAnnotations;

namespace WeatherAggregator.Services;

/// <summary>
/// Back-off limits for upstream weather sources. Bound from the "UpstreamBackOff" section
/// of configuration (data-model.md "Back-off options").
/// </summary>
public class UpstreamBackOffOptions
{
    public const string SectionName = "UpstreamBackOff";

    /// <summary>Time limit for one upstream lookup, in seconds.</summary>
    [Range(1, int.MaxValue)]
    public int CallTimeoutSeconds { get; set; } = 10;

    /// <summary>Cooldown after the first consecutive failure, in seconds.</summary>
    [Range(1, int.MaxValue)]
    public int CooldownStartSeconds { get; set; } = 30;

    /// <summary>Upper bound for any cooldown, in seconds. Must be at least CooldownStartSeconds.</summary>
    [Range(1, int.MaxValue)]
    public int CooldownMaxSeconds { get; set; } = 300;
}
