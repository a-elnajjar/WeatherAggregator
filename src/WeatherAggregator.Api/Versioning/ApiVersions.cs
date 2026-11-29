using Asp.Versioning;

namespace WeatherAggregator.Versioning;

// Single source of truth for API versions.
// Attributes need compile-time constants, so versions are `const double` (an enum can't be used in [ApiVersion]).
//
// To add a version:   add a const below, then add [ApiVersion(ApiVersions.Vx_y)] to the controller(s).
// To change default:  point Default at the new version.
public static class ApiVersions
{
    public const double V1_5 = 1.5;

    /// <summary>Version assumed when a request doesn't specify one.</summary>
    public static readonly ApiVersion Default = new(V1_5);
}
