using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class WmtordOrderDataToSapXmlMappingHandler : MappingHandlerBase<JsonElement, XDocument>
{
    public override string MappingKey => MappingKeys.WmtordOrderDataToSapXml;

    public override Task<XDocument> HandleAsync(
        JsonElement input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var headerInput = GetPropertyOrDefault(input, "header");
        var header = new XElement("E1LTORH",
            new XElement("TANUM", GetString(headerInput, "tanum")),
            new XElement("BETYP", GetString(headerInput, "betyp")),
            new XElement("LZNUM", GetString(headerInput, "lznum")),
            new XElement("TAPRI", GetString(headerInput, "tapri")),
            new XElement("BENUM", GetString(headerInput, "benum")));

        AddOptional(header, "REFNR", GetOptionalString(headerInput, "refnr"));
        AddOptional(header, "PLDAT", GetOptionalString(headerInput, "pldat"));
        AddOptional(header, "PZEIT", GetOptionalString(headerInput, "pzeit"));

        foreach (var line in EnumerateArrayOrEmpty(input, "lines"))
        {
            var lineElement = new XElement("E1LTORI",
                new XElement("TAPOS", GetString(line, "tapos")),
                new XElement("MATNR", GetString(line, "matnr")),
                new XElement("CHARG", GetString(line, "charg")),
                new XElement("LETYP", GetString(line, "letyp")));

            AddOptional(lineElement, "NLENR", GetOptionalString(line, "nlenr"));
            AddOptional(lineElement, "LGTOR", GetOptionalString(line, "lgtor"));
            AddOptional(lineElement, "BESTQ", GetOptionalString(line, "bestq"));
            AddOptional(lineElement, "NSOLA", GetOptionalString(line, "nsola"));
            AddOptional(lineElement, "VFDAT", GetOptionalString(line, "vfdat"));

            var metricsInput = GetPropertyOrDefault(line, "z1ltori");
            var netWeight = GetOptionalString(metricsInput, "ntgew");
            var grossWeight = GetOptionalString(metricsInput, "brgew");
            var palletCount = GetOptionalString(metricsInput, "palCount");
            if (!string.IsNullOrWhiteSpace(netWeight) ||
                !string.IsNullOrWhiteSpace(grossWeight) ||
                !string.IsNullOrWhiteSpace(palletCount))
            {
                var metrics = new XElement("Z1LTORI");
                AddOptional(metrics, "NTGEW", netWeight);
                AddOptional(metrics, "BRGEW", grossWeight);
                AddOptional(metrics, "PAL_COUNT", palletCount);
                lineElement.Add(metrics);
            }

            foreach (var classification in EnumerateArrayOrEmpty(line, "zmatmasClaf"))
            {
                lineElement.Add(new XElement("ZMATMAS_CLAF",
                    new XElement("ATNAM", GetString(classification, "atnam")),
                    new XElement("AUSP1", GetString(classification, "ausp1"))));
            }

            foreach (var storageCategory in EnumerateArrayOrEmpty(line, "z1movuStcat"))
            {
                var storageCategoryElement = new XElement("Z1MOVU_STCAT");
                AddOptional(storageCategoryElement, "MOV_CRTYP", GetOptionalString(storageCategory, "movCrtyp"));
                AddOptional(storageCategoryElement, "MOV_STCAT", GetOptionalString(storageCategory, "movStcat"));
                AddOptional(storageCategoryElement, "MOV_CPROP", GetOptionalString(storageCategory, "movCprop"));
                lineElement.Add(storageCategoryElement);
            }

            header.Add(lineElement);
        }

        return Task.FromResult(new XDocument(
            new XElement("ZWMTOID01_EWMS",
                new XElement("IDOC", header))));
    }

    private static void AddOptional(XElement parent, string elementName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        parent.Add(new XElement(elementName, value));
    }

    private static JsonElement GetPropertyOrDefault(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var property))
        {
            return property;
        }

        return default;
    }

    private static string GetString(JsonElement element, string propertyName)
        => GetOptionalString(element, propertyName) ?? string.Empty;

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        var property = GetPropertyOrDefault(element, propertyName);
        return property.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            JsonValueKind.True => bool.TrueString.ToLowerInvariant(),
            JsonValueKind.False => bool.FalseString.ToLowerInvariant(),
            _ => property.ToString()
        };
    }

    private static IEnumerable<JsonElement> EnumerateArrayOrEmpty(JsonElement element, string propertyName)
    {
        var property = GetPropertyOrDefault(element, propertyName);
        if (property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return property.EnumerateArray();
    }
}
