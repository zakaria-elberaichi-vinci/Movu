using System.Globalization;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class MovuOrderToWmtordOrderDataMappingHandler : MappingHandlerBase<MovuInboundOrder, WmtordOrderDataDocument>
{
    private const string PlaceholderLiteral = "string";

    public override string MappingKey => MappingKeys.MovuOrderToWmtordOrderData;

    public override Task<WmtordOrderDataDocument> HandleAsync(
        MovuInboundOrder input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var lines = new List<WmtordOrderLine>();

        foreach (var candidate in input.OrderLines ?? [])
        {
            if (!TryMapLine(candidate, lines.Count + 1, context, out var mappedLine) || mappedLine is null)
            {
                continue;
            }

            lines.Add(mappedLine);
        }

        if (lines.Count == 0)
        {
            context.AddWarning("The MOVU order payload did not contain any sendable order lines.");
        }

        return Task.FromResult(new WmtordOrderDataDocument
        {
            Header = new WmtordHeader
            {
                Tanum = SanitizeRequired(input.Id),
                Betyp = ResolveOrderType(input.Type),
                Lznum = SanitizeRequired(input.Terminal),
                Tapri = input.Priority?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                Benum = SanitizeRequired(input.Barcode),
                Refnr = SanitizeOptional(input.Id),
                Pldat = input.Due?.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                Pzeit = input.Due?.UtcDateTime.ToString("HHmmss", CultureInfo.InvariantCulture)
            },
            Lines = lines
        });
    }

    private static bool TryMapLine(
        MovuInboundOrderLine candidate,
        int lineIndex,
        MappingExecutionContext context,
        out WmtordOrderLine? mappedLine)
    {
        mappedLine = null;

        if (candidate.StorageProfile is null)
        {
            context.AddWarning($"Skipped MOVU order line '{candidate.Id ?? "<missing>"}' because storageProfile is missing.");
            return false;
        }

        if (IsPlaceholderValue(candidate.Id) ||
            IsPlaceholderValue(candidate.HandlingUnitId) ||
            IsPlaceholderValue(candidate.StorageProfile.StockId))
        {
            context.AddWarning($"Skipped MOVU order line '{candidate.Id ?? "<missing>"}' because it only contains placeholder values.");
            return false;
        }

        mappedLine = new WmtordOrderLine
        {
            Tapos = (lineIndex * 10).ToString(CultureInfo.InvariantCulture),
            Matnr = SanitizeRequired(candidate.StorageProfile.StockId),
            Charg = ResolveBatch(candidate.StorageProfile.CustomProperties),
            Letyp = SanitizeRequired(candidate.StorageProfile.CarrierType),
            Nlenr = SanitizeRequired(candidate.HandlingUnitId),
            Lgtor = SanitizeOptional(candidate.Gate),
            Bestq = SanitizeOptional(candidate.StorageProfile.Quality),
            Nsola = FormatNumber(candidate.StorageProfile.Quantity),
            Vfdat = candidate.StorageProfile.BestBefore?.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            Z1ltori = CreateMetrics(candidate.StorageProfile.Dimensions?.Weight),
            ZmatmasClaf = CreateDimensions(candidate.StorageProfile.Dimensions),
            Z1movuStcat = CreateStorageCategories(candidate.StorageProfile)
        };

        return true;
    }

    private static WmtordLineMetrics CreateMetrics(double? weight)
    {
        var weightValue = FormatNumber(weight);

        return new WmtordLineMetrics
        {
            Ntgew = weightValue,
            Brgew = weightValue,
            PalCount = "1"
        };
    }

    private static IReadOnlyList<WmtordClassification> CreateDimensions(MovuInboundDimensions? dimensions)
    {
        var classifications = new List<WmtordClassification>();

        AddDimension(classifications, "PALLET_LENGTH_CM", dimensions?.Length);
        AddDimension(classifications, "PALLET_WIDTH_CM", dimensions?.Width);
        AddDimension(classifications, "PALLET_HEIGHT_CM", dimensions?.Height);

        return classifications;
    }

    private static void AddDimension(List<WmtordClassification> target, string name, double? value)
    {
        var formattedValue = FormatNumber(value);
        if (string.IsNullOrEmpty(formattedValue))
        {
            return;
        }

        target.Add(new WmtordClassification
        {
            Atnam = name,
            Ausp1 = formattedValue
        });
    }

    private static IReadOnlyList<WmtordStorageCategory> CreateStorageCategories(MovuInboundStorageProfile storageProfile)
    {
        return (storageProfile.StorageCategories ?? [])
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .Select(category => new WmtordStorageCategory
            {
                MovCrtyp = SanitizeOptional(storageProfile.CarrierType),
                MovStcat = category.Trim()
            })
            .ToList();
    }

    private static string ResolveBatch(IReadOnlyDictionary<string, string>? customProperties)
    {
        if (customProperties is null)
        {
            return string.Empty;
        }

        return FirstNonEmpty(
            GetDictionaryValue(customProperties, "batch"),
            GetDictionaryValue(customProperties, "lot"),
            GetDictionaryValue(customProperties, "supplierLot"));
    }

    private static string? GetDictionaryValue(IReadOnlyDictionary<string, string> values, string key)
    {
        return values.TryGetValue(key, out var value)
            ? value
            : values.FirstOrDefault(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static string ResolveOrderType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return string.Empty;
        }

        return type.Trim().StartsWith("in", StringComparison.OrdinalIgnoreCase)
            ? "I"
            : type.Trim().StartsWith("out", StringComparison.OrdinalIgnoreCase)
                ? "O"
                : type.Trim().ToUpperInvariant();
    }

    private static string SanitizeRequired(string? value)
    {
        return IsPlaceholderValue(value)
            ? string.Empty
            : value!.Trim();
    }

    private static string? SanitizeOptional(string? value)
    {
        return IsPlaceholderValue(value)
            ? null
            : value!.Trim();
    }

    private static bool IsPlaceholderValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ||
            value.Trim().Equals(PlaceholderLiteral, StringComparison.OrdinalIgnoreCase);
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                !value.Trim().Equals(PlaceholderLiteral, StringComparison.OrdinalIgnoreCase))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }

    private static string? FormatNumber(double? value)
    {
        if (value is null)
        {
            return null;
        }

        var roundedValue = Math.Round(value.Value, 3, MidpointRounding.AwayFromZero);
        return Math.Abs(roundedValue % 1) < double.Epsilon
            ? roundedValue.ToString("0", CultureInfo.InvariantCulture)
            : roundedValue.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
