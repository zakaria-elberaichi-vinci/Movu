using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("Send", Namespace = SendNamespace)]
public sealed class WmcaSendIdoc
{
    public const string SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMCAID01//750/Send";
    public const string TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMCAID01//750";
    public const string CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    [XmlElement("idocData", Namespace = SendNamespace)]
    public WmcaSendIdocData IdocData { get; set; } = new();
}

public sealed class WmcaSendIdocData
{
    [XmlElement("EDI_DC40", Namespace = WmcaSendIdoc.TypesNamespace)]
    public WmcaSendControlRecord ControlRecord { get; set; } = new();

    [XmlElement("E2LTCAH001", Namespace = WmcaSendIdoc.TypesNamespace)]
    public WmcaSendCancellationHeaderSegment Header { get; set; } = new();
}

public sealed class WmcaSendControlRecord
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("TABNAM", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string TabNam { get; set; } = string.Empty;

    [XmlElement("MANDT", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string Mandt { get; set; } = string.Empty;

    [XmlElement("DOCNUM", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string DocNum { get; set; } = string.Empty;

    [XmlElement("DIRECT", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string Direct { get; set; } = string.Empty;

    [XmlElement("IDOCTYP", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string IdocType { get; set; } = string.Empty;

    [XmlElement("MESTYP", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string MessageType { get; set; } = string.Empty;

    [XmlElement("STDMES", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string StandardMessageType { get; set; } = string.Empty;

    [XmlElement("SNDPRT", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string SenderPartnerType { get; set; } = string.Empty;

    [XmlElement("SNDPRN", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string SenderPartner { get; set; } = string.Empty;

    [XmlElement("CREDAT", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string CreatedOn { get; set; } = string.Empty;

    [XmlElement("CRETIM", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string CreatedAt { get; set; } = string.Empty;

    [XmlElement("REFMES", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string ReferenceMessage { get; set; } = string.Empty;

    [XmlElement("ARCKEY", Namespace = WmcaSendIdoc.CommonNamespace)]
    public string ArchiveKey { get; set; } = string.Empty;
}

public sealed class WmcaSendCancellationHeaderSegment
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("LGNUM", Namespace = WmcaSendIdoc.TypesNamespace)]
    public string WarehouseNumber { get; set; } = string.Empty;

    [XmlElement("TANUM", Namespace = WmcaSendIdoc.TypesNamespace)]
    public string TransferOrderNumber { get; set; } = string.Empty;

    [XmlElement("CANCL", Namespace = WmcaSendIdoc.TypesNamespace)]
    public string CancellationConfirmed { get; set; } = string.Empty;

    [XmlElement("E2LTCAI001", Namespace = WmcaSendIdoc.TypesNamespace)]
    public WmcaSendCancellationItemSegment Item { get; set; } = new();
}

public sealed class WmcaSendCancellationItemSegment
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("TAPOS", Namespace = WmcaSendIdoc.TypesNamespace)]
    public string TransferOrderItem { get; set; } = string.Empty;
}
