using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

public class ControlRecord
{
    [XmlElement("DOCNUM")]
    public string? DocNum { get; set; }

    [XmlElement("IDOCTYP")]
    public string? IdocType { get; set; }

    [XmlElement("MESTYP")]
    public string? MessageType { get; set; }

    [XmlElement("RCVPOR")]
    public string? ReceiverPort { get; set; }

    [XmlElement("RCVPRN")]
    public string? ReceiverPartner { get; set; }
}
