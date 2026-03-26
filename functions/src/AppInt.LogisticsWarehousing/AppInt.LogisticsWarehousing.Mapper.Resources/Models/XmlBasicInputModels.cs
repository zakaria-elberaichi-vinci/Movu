using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

[XmlRoot("document")]
public sealed class XmlBasicInputDocument
{
    [XmlElement("name")]
    public string? Name { get; set; }

    [XmlElement("category")]
    public string? Category { get; set; }

    [XmlArray("items")]
    [XmlArrayItem("item")]
    public List<XmlBasicInputItem>? Items { get; set; }
}

public sealed class XmlBasicInputItem
{
    [XmlAttribute("sku")]
    public string? Sku { get; set; }

    [XmlText]
    public string? Quantity { get; set; }
}
