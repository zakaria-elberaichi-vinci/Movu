using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("ZWMCATO_EWMS")]
public class WmcaId01Idoc
{
    [XmlElement("IDOC")]
    public WmcaId01IdocElement? Idoc { get; set; }

    [XmlIgnore]
    public ControlRecord? ControlRecord => Idoc?.ControlRecord;

    [XmlIgnore]
    public E1Ltcah? Header => Idoc?.E1Ltcah;
}

public class WmcaId01IdocElement
{
    [XmlElement("EDI_DC40")]
    public ControlRecord? ControlRecord { get; set; }

    [XmlElement("E1LTCAH")]
    public E1Ltcah? E1Ltcah { get; set; }
}

public class E1Ltcah
{
    [XmlElement("CNAME")]
    public string? CName { get; set; }

    [XmlElement("TANUM")]
    public string? TaNum { get; set; }
}
