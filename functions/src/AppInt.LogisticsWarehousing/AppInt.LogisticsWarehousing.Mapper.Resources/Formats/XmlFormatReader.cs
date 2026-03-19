using System.Xml;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class XmlFormatReader : IFormatReader
{
    public string Format => FormatNames.Xml;

    public Task<object> ReadAsync(string payload, CancellationToken cancellationToken)
    {
        try
        {
            return Task.FromResult<object>(XDocument.Parse(payload, LoadOptions.None));
        }
        catch (XmlException exception)
        {
            throw new PayloadParsingException(FormatNames.Xml, "The payload is not valid XML.", exception);
        }
    }
}

