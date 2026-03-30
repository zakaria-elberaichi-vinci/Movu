using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class XmlFormatReader : IFormatReader
{
    public string Format => FormatNames.Xml;

    public Task<object> ReadAsync(string payload, Type declaredType, CancellationToken cancellationToken)
    {
        try
        {
            if (declaredType == typeof(XDocument) || declaredType == typeof(object))
            {
                return Task.FromResult<object>(XDocument.Parse(payload, LoadOptions.None));
            }

            var serializer = new XmlSerializer(declaredType);
            using var stringReader = new StringReader(payload);
            using var xmlReader = XmlReader.Create(stringReader, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit
            });

            var typedPayload = serializer.Deserialize(xmlReader);
            if (typedPayload is null)
            {
                throw new PayloadParsingException(
                    FormatNames.Xml,
                    $"The payload could not be deserialized as '{declaredType.Name}'.");
            }

            return Task.FromResult(typedPayload);
        }
        catch (PayloadParsingException)
        {
            throw;
        }
        catch (InvalidOperationException exception)
        {
            throw new PayloadParsingException(
                FormatNames.Xml,
                $"The payload could not be deserialized as '{declaredType.Name}'.",
                exception);
        }
        catch (XmlException exception)
        {
            throw new PayloadParsingException(FormatNames.Xml, "The payload is not valid XML.", exception);
        }
    }
}
