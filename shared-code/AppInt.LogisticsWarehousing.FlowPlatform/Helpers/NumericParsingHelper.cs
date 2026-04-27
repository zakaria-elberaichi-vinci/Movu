using System.Globalization;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Helpers;

public static class NumericParsingHelper
{
    public static int? ParseNullableIntInvariant(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return null;
        }

        if (parsed < int.MinValue || parsed > int.MaxValue)
        {
            return null;
        }

        if (decimal.Truncate(parsed) != parsed)
        {
            return null;
        }

        return (int)parsed;
    }
}
