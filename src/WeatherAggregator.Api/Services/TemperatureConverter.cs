namespace WeatherAggregator.Services;

internal static class TemperatureConverter
{
    internal static double? ToCelsius(double? value, string? unit)
    {
        if (value is null)
            return null;

        return unit switch
        {
            "C" or "°C" or "wmoUnit:degC" => value,
            "F" or "°F" or "wmoUnit:degF" => (value.Value - 32) * 5 / 9,
            _ => throw new InvalidDataException($"Unsupported temperature unit: {unit ?? "(missing)"}")
        };
    }
}
