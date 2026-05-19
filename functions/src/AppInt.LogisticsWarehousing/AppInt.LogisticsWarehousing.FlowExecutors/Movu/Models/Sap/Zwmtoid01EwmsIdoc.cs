using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("ZWMTOID01_EWMS")]
public class Zwmtoid01EwmsIdoc
{
    [XmlElement("IDOC")]
    public Zwmtoid01IdocElement? Idoc { get; set; }

    [XmlIgnore]
    public ControlRecord? ControlRecord => Idoc?.ControlRecord;

    [XmlIgnore]
    public E1Ltorh? Header => Idoc?.E1Ltorh;
}

public class Zwmtoid01IdocElement
{
    [XmlElement("EDI_DC40")]
    public ControlRecord? ControlRecord { get; set; }

    [XmlElement("E1LTORH")]
    public E1Ltorh? E1Ltorh { get; set; }
}

public class E1Ltorh
{
    [XmlElement("BETYP")]
    public string? BeTyp { get; set; }

    [XmlElement("LZNUM")]
    public string? LzNum { get; set; }

    [XmlElement("TANUM")]
    public string? TaNum { get; set; }

    [XmlElement("SOLEX")]
    public string? Solex { get; set; }

    [XmlElement("PLDAT")]
    public string? PlDat { get; set; }

    [XmlElement("PZEIT")]
    public string? PZeit { get; set; }

    [XmlElement("REFNR")]
    public string? RefNr { get; set; }

    [XmlElement("TAPRI")]
    public string? TaPri { get; set; }

    [XmlElement("LGTOR")]
    public string? LgTor { get; set; }

    [XmlElement("QUEUE")]
    public string? Queue { get; set; }

    [XmlElement("E1LTORI")]
    public List<E1LtorI>? OrderLines { get; set; }
}

public class E1LtorI
{
    [XmlElement("MATNR")]
    public string? MatNr { get; set; }

    [XmlElement("CHARG")]
    public string? Charg { get; set; }

    [XmlElement("VLENR")]
    public string? VlEnr { get; set; }

    [XmlElement("NLENR")]
    public string? NlEnr { get; set; }

    [XmlElement("BESTQ")]
    public string? BestQ { get; set; }

    [XmlElement("VFDAT")]
    public string? VfDat { get; set; }

    [XmlElement("LGTOR")]
    public string? LgTor { get; set; }

    [XmlElement("Z1LTORI")]
    public Z1LtorI? Z1LtorI { get; set; }
    [XmlElement("VLPLA")]
    public string? VlPla { get; set; }

    [XmlElement("ABLAD")]
    public string? Ablad { get; set; }

    [XmlElement("VLTYP")]
    public string? VlTyp { get; set; }

    [XmlElement("ZMATMAS_CLAF")]
    public List<ZmatmasClaf>? ZmatmasClaf { get; set; }

    [XmlElement("Z1MOVU_STCAT")]
    public List<Z1MovuStcat>? Z1MovuStcat { get; set; }
}

public class Z1LtorI
{
    [XmlElement("VSOLA")]
    public string? Vsola { get; set; }

    [XmlElement("ALTME")]
    public string? AltMe { get; set; }

    [XmlElement("BRGEW")]
    public string? BrGew { get; set; }

    [XmlElement("PAL_COUNT")]
    public string? PalCount { get; set; }
}

public class ZmatmasClaf
{
    [XmlElement("ATNAM")]
    public string? AtNam { get; set; }

    [XmlElement("AUSP1")]
    public string? AusP1 { get; set; }
}

public class Z1MovuStcat
{
    [XmlElement("MOV_STCAT")]
    public string? MovStcat { get; set; }

    [XmlElement("MOV_CRTYP")]
    public string? MovCrtyp { get; set; }

    [XmlElement("MOV_CPROP")]
    public string? MovCprop { get; set; }
}
