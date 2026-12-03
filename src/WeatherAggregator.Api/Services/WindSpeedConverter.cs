using System.Globalization;
using System.Text.RegularExpressions;

namespace WeatherAggregator.Services;

// All wind speeds leave the providers as km/h numbers; directions as degrees (0–360).
internal static partial class WindSpeedConverter
{
    private const double KmhPerMph = 1.609344;
    private const double KmhPerMs = 3.6;
    private const double KmhPerKnot = 1.852;

    // Numeric observation value + unit code -> km/h (1 decimal).
    internal static double? ToKmh(double? value, string? unit)
    {
        if (value is null)
            return null;

        var kmh = unit switch
        {
            "km/h" or "kph" or "wmoUnit:km_h-1" => value.Value,
            "mph" or "wmoUnit:mi_h-1"           => value.Value * KmhPerMph,
            "m/s" or "wmoUnit:m_s-1"            => value.Value * KmhPerMs,
            "kt" or "kn" or "wmoUnit:kn"        => value.Value * KmhPerKnot,
            _ => throw new InvalidDataException($"Unsupported wind speed unit: {unit ?? "(missing)"}")
        };
        return Math.Round(kmh, 1);
    }

    // Calm wind (speed 0) has no direction; upstream sends 0°, which would wrongly read as "from the north".
    internal static double? DirectionOrNullIfCalm(double? speed, double? direction) =>
        speed == 0 ? null : direction;

    // NWS forecast text ("5 mph", "5 to 10 mph") -> km/h number. Ranges use the upper value.
    internal static double? ParseForecastText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var numbers = Number().Matches(text)
            .Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))
            .ToList();
        if (numbers.Count == 0)
            return null;

        var max = numbers.Max();
        var isMph = text.Contains("mph", StringComparison.OrdinalIgnoreCase);
        return Math.Round(isMph ? max * KmhPerMph : max);
    }

    private static readonly string[] CompassPoints =
        ["N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW"];

    // Compass text ("W", "NNE") -> degrees. Variable/calm/unknown -> null.
    internal static double? CompassToDegrees(string? compass)
    {
        if (string.IsNullOrWhiteSpace(compass))
            return null;

        var index = Array.IndexOf(CompassPoints, compass.Trim().ToUpperInvariant());
        return index < 0 ? null : index * 22.5;
    }

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex Number();
}
