using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("ZWMMBID02")]
public class Zwmmbxy01EwmsIdoc
{
    [XmlElement("IDOC")]
    public Zwmmbxy01IdocElement? Idoc { get; set; }

    [XmlIgnore]
    public ControlRecord? ControlRecord => Idoc?.ControlRecord;

    [XmlIgnore]
    public List<E1MbxyI>? Segments => Idoc?.Header?.E1MbxyI ?? Idoc?.E1MbxyI;
}

public class Zwmmbxy01IdocElement
{
    [XmlElement("EDI_DC40")]
    public ControlRecord? ControlRecord { get; set; }

    [XmlElement("E1MBXYH")]
    public E1MbxyH? Header { get; set; }

    // Fallback for payloads where E1MBXYI is directly under IDOC.
    [XmlElement("E1MBXYI")]
    public List<E1MbxyI>? E1MbxyI { get; set; }
}

public class E1MbxyH
{
    [XmlElement("E1MBXYI")]
    public List<E1MbxyI>? E1MbxyI { get; set; }
}

public class E1MbxyI
{
    [XmlElement("SHKZG")]
    public string? Shkzg { get; set; }

    [XmlElement("INSMK")]
    public string? Insmk { get; set; }

    [XmlElement("VFDAT")]
    public string? VfDat { get; set; }

    [XmlElement("EXIDV")]
    public string? ExIdv { get; set; }

    [XmlElement("Z1MBXYI")]
    public Z1MbxyI? Z1MbxyI { get; set; }
}

public class Z1MbxyI
{
    [XmlElement("EXIDV")]
    public string? ExIdv { get; set; }
}
