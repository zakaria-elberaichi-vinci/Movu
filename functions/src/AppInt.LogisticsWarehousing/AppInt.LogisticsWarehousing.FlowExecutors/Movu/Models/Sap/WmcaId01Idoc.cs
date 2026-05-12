using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("WMCAID01")]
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
    [XmlElement("LGNUM")]
    public string? LgNum { get; set; }

    [XmlElement("BETYP")]
    public string? BeTyp { get; set; }

    [XmlElement("LZNUM")]
    public string? LzNum { get; set; }

    [XmlElement("CNAME")]
    public string? CName { get; set; }

    [XmlElement("TANUM")]
    public string? TaNum { get; set; }

    [XmlElement("CANRQ")]
    public string? CanRq { get; set; }

    [XmlElement("SOLEX")]
    public string? Solex { get; set; }

    [XmlElement("E1LTCAI")]
    public List<E1Ltcai>? OrderLines { get; set; }
}

public class E1Ltcai
{
    [XmlElement("TAPOS")]
    public string? TaPos { get; set; }

    [XmlElement("VLENR")]
    public string? VlEnr { get; set; }

    [XmlElement("NLENR")]
    public string? NlEnr { get; set; }
}
