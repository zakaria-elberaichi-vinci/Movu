using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class XmlFormatWriter : IFormatWriter
{
    public string Format => FormatNames.Xml;

    public string FileExtension => ".xml";

    public string ContentType => "application/xml";

    public string Write(object? value, Type declaredType)
    {
        if (value is XDocument xmlDocument)
        {
            return xmlDocument.ToString(SaveOptions.DisableFormatting);
        }

        if (value is XElement xmlElement)
        {
            return xmlElement.ToString(SaveOptions.DisableFormatting);
        }

        var outputDocument = new XDocument(BuildElement("result", value, declaredType));
        return outputDocument.ToString(SaveOptions.DisableFormatting);
    }

    private static XElement BuildElement(string elementName, object? value, Type? declaredType = null)
    {
        var element = new XElement(elementName);

        if (value is null)
        {
            return element;
        }

        switch (value)
        {
            case JsonElement jsonElement:
                AppendJsonElementContent(element, jsonElement);
                return element;
            case IDictionary<string, object?> dictionary:
                foreach (var pair in dictionary)
                {
                    if (pair.Value is not null)
                    {
                        element.Add(BuildElement(pair.Key, pair.Value));
                    }
                }

                return element;
            case IEnumerable enumerable when value is not string:
                foreach (var item in enumerable)
                {
                    if (item is not null)
                    {
                        element.Add(BuildElement("item", item));
                    }
                }

                return element;
            default:
                if (!IsComplexType(value.GetType()))
                {
                    element.Value = ConvertToInvariantString(value);
                    return element;
                }

                AppendJsonElementContent(
                    element,
                    JsonSerializer.SerializeToElement(
                        value,
                        declaredType ?? value.GetType(),
                        MapperJsonSerializer.Options));

                return element;
        }
    }

    private static bool IsComplexType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;

        return !(effectiveType.IsPrimitive
            || effectiveType.IsEnum
            || effectiveType == typeof(string)
            || effectiveType == typeof(decimal)
            || effectiveType == typeof(Guid)
            || effectiveType == typeof(DateTime)
            || effectiveType == typeof(DateTimeOffset)
            || effectiveType == typeof(DateOnly)
            || effectiveType == typeof(TimeOnly)
            || effectiveType == typeof(TimeSpan));
    }

    private static void AppendJsonElementContent(XElement parent, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    parent.Add(BuildElement(property.Name, property.Value));
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    parent.Add(BuildElement("item", item));
                }

                break;
            case JsonValueKind.String:
                parent.Value = element.GetString() ?? string.Empty;
                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                parent.Value = element.ToString();
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                break;
            default:
                parent.Value = element.ToString();
                break;
        }
    }

    private static string ConvertToInvariantString(object value)
    {
        return value switch
        {
            string stringValue => stringValue,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }
}
