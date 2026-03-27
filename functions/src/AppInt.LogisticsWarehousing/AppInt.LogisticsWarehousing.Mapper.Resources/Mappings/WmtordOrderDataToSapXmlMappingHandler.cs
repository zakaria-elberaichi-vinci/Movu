using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class WmtordOrderDataToSapXmlMappingHandler : MappingHandlerBase<JsonElement, XDocument>
{
    private static readonly XNamespace SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTOID01//750/Send";
    private static readonly XNamespace TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTOID01//750";
    private static readonly XNamespace CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    public override string MappingKey => MappingKeys.WmtordOrderDataToSapXml;

    public override Task<XDocument> HandleAsync(
        JsonElement input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var headerInput = GetPropertyOrDefault(input, "header");
        var header = CreateTypesElement("E2LTORH004",
            CreateTypesElement("TANUM", GetString(headerInput, "tanum")),
            CreateTypesElement("BETYP", GetString(headerInput, "betyp")),
            CreateTypesElement("LZNUM", GetString(headerInput, "lznum")),
            CreateTypesElement("TAPRI", GetString(headerInput, "tapri")),
            CreateTypesElement("BENUM", GetString(headerInput, "benum")));

        AddOptionalTypesElement(header, "REFNR", GetOptionalString(headerInput, "refnr"));
        AddOptionalTypesElement(header, "PLDAT", GetOptionalString(headerInput, "pldat"));
        AddOptionalTypesElement(header, "PZEIT", GetOptionalString(headerInput, "pzeit"));

        foreach (var line in EnumerateArrayOrEmpty(input, "lines"))
        {
            var lineGroup = CreateTypesElement("E2LTORI005GRP");
            var lineElement = CreateTypesElement("E2LTORI005",
                CreateTypesElement("TAPOS", GetString(line, "tapos")),
                CreateTypesElement("MATNR", GetString(line, "matnr")),
                CreateTypesElement("CHARG", GetString(line, "charg")),
                CreateTypesElement("LETYP", GetString(line, "letyp")));

            AddOptionalTypesElement(lineElement, "NLENR", GetOptionalString(line, "nlenr"));
            AddOptionalTypesElement(lineElement, "LGTOR", GetOptionalString(line, "lgtor"));
            AddOptionalTypesElement(lineElement, "BESTQ", GetOptionalString(line, "bestq"));
            AddOptionalTypesElement(lineElement, "NSOLA", GetOptionalString(line, "nsola"));
            AddOptionalTypesElement(lineElement, "VFDAT", GetOptionalString(line, "vfdat"));

            var metricsInput = GetPropertyOrDefault(line, "z1ltori");
            var netWeight = GetOptionalString(metricsInput, "ntgew");
            var grossWeight = GetOptionalString(metricsInput, "brgew");
            var palletCount = GetOptionalString(metricsInput, "palCount");
            if (!string.IsNullOrWhiteSpace(netWeight) ||
                !string.IsNullOrWhiteSpace(grossWeight) ||
                !string.IsNullOrWhiteSpace(palletCount))
            {
                var metrics = CreateTypesElement("Z1LTORI000");
                AddOptionalTypesElement(metrics, "NTGEW", netWeight);
                AddOptionalTypesElement(metrics, "BRGEW", grossWeight);
                AddOptionalTypesElement(metrics, "PAL_COUNT", palletCount);
                lineGroup.Add(metrics);
            }

            foreach (var classification in EnumerateArrayOrEmpty(line, "zmatmasClaf"))
            {
                lineGroup.Add(CreateTypesElement("ZMATMAS_CLAF000",
                    CreateTypesElement("ATNAM", GetString(classification, "atnam")),
                    CreateTypesElement("AUSP1", GetString(classification, "ausp1"))));
            }

            foreach (var storageCategory in EnumerateArrayOrEmpty(line, "z1movuStcat"))
            {
                var storageCategoryElement = CreateTypesElement("Z1MOVU_STCAT000");
                AddOptionalTypesElement(storageCategoryElement, "MOV_CRTYP", GetOptionalString(storageCategory, "movCrtyp"));
                AddOptionalTypesElement(storageCategoryElement, "MOV_STCAT", GetOptionalString(storageCategory, "movStcat"));
                AddOptionalTypesElement(storageCategoryElement, "MOV_CPROP", GetOptionalString(storageCategory, "movCprop"));
                lineGroup.Add(storageCategoryElement);
            }

            lineGroup.AddFirst(lineElement);
            header.Add(lineGroup);
        }

        var controlRecord = CreateSegment("EDI_DC40",
            CreateCommonElement("TABNAM", "EDI_DC40"),
            CreateCommonElement("MANDT", "100"),
            CreateCommonElement("DOCNUM", string.Empty),
            CreateCommonElement("DIRECT", "2"),
            CreateCommonElement("IDOCTYP", "WMTOID01"),
            CreateCommonElement("CIMTYP", "ZWMTOID01_EWMS"),
            CreateCommonElement("MESTYP", "WMTORD"),
            CreateCommonElement("STDMES", "WMTORD"),
            CreateCommonElement("SNDPRT", "LS"),
            CreateCommonElement("CREDAT", GetOptionalString(headerInput, "pldat") ?? string.Empty),
            CreateCommonElement("CRETIM", GetOptionalString(headerInput, "pzeit") ?? string.Empty),
            CreateCommonElement("REFMES", FirstNonEmpty(GetOptionalString(headerInput, "refnr"), GetOptionalString(headerInput, "tanum"))),
            CreateCommonElement("ARCKEY", "PENDING_CORRELATION"));

        return Task.FromResult(new XDocument(
            new XElement(SendNamespace + "Send",
                new XElement(SendNamespace + "idocData",
                    controlRecord,
                    header))));
    }

    private static XElement CreateSegment(string name, params object[] content)
    {
        var element = new XElement(TypesNamespace + name, content);
        element.SetAttributeValue("SEGMENT", "1");
        return element;
    }

    private static XElement CreateTypesElement(string name, string value)
        => new(TypesNamespace + name, value);

    private static XElement CreateTypesElement(string name, params object[] content)
        => new(TypesNamespace + name, content);

    private static XElement CreateCommonElement(string name, string value)
        => new(CommonNamespace + name, value);

    private static void AddOptionalTypesElement(XElement parent, string elementName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        parent.Add(CreateTypesElement(elementName, value));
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

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }
}
