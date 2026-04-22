using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("ZZSALDI_REQUEST")]
public class ZzsaldiRequestIdoc
{
    [XmlElement("IDOC")]
    public ZzsaldiIdocElement? Idoc { get; set; }

    [XmlIgnore]
    public ControlRecord? ControlRecord => Idoc?.ControlRecord;

    [XmlIgnore]
    public Zzsaldi01? Zzsaldi01 => Idoc?.Zzsaldi01;
}

public class ZzsaldiIdocElement
{
    [XmlElement("EDI_DC40")]
    public ControlRecord? ControlRecord { get; set; }

    [XmlElement("ZZSALDI01")]
    public Zzsaldi01? Zzsaldi01 { get; set; }
}

public class Zzsaldi01
{
    [XmlElement("EXIDV")]
    public string? ExIdv { get; set; }
}
