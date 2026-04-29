using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("Send", Namespace = SendNamespace)]
public sealed class WmtocoSendIdoc
{
    public const string SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send";
    public const string TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750";
    public const string CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    [XmlElement("idocData", Namespace = SendNamespace)]
    public List<WmtocoSendIdocData> IdocData { get; set; } = [];
}

public sealed class WmtocoSendIdocData
{
    [XmlElement("EDI_DC40", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public WmtocoSendControlRecord ControlRecord { get; set; } = new();

    [XmlElement("E2LTCOX002", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public WmtocoSendInboundStorageUnitSegment? InboundStorageUnit { get; set; }

    [XmlElement("E2LCOHU000", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public WmtocoSendOutboundHuSegment? OutboundHu { get; set; }

    [XmlElement("E2LTCOH003", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public WmtocoSendOutboundHeaderSegment? OutboundHeader { get; set; }
}

public sealed class WmtocoSendControlRecord
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("TABNAM", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string TabNam { get; set; } = string.Empty;

    [XmlElement("MANDT", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string Mandt { get; set; } = string.Empty;

    [XmlElement("DOCNUM", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string DocNum { get; set; } = string.Empty;

    [XmlElement("DIRECT", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string Direct { get; set; } = string.Empty;

    [XmlElement("IDOCTYP", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string IdocType { get; set; } = string.Empty;

    [XmlElement("MESTYP", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string MessageType { get; set; } = string.Empty;

    [XmlElement("STDMES", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string StandardMessageType { get; set; } = string.Empty;

    [XmlElement("SNDPRT", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string SenderPartnerType { get; set; } = string.Empty;

    [XmlElement("SNDPRN", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string SenderPartner { get; set; } = string.Empty;

    [XmlElement("CREDAT", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string CreatedOn { get; set; } = string.Empty;

    [XmlElement("CRETIM", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string CreatedAt { get; set; } = string.Empty;

    [XmlElement("REFMES", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string ReferenceMessage { get; set; } = string.Empty;

    [XmlElement("ARCKEY", Namespace = WmtocoSendIdoc.CommonNamespace)]
    public string ArchiveKey { get; set; } = string.Empty;
}

public sealed class WmtocoSendInboundStorageUnitSegment
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("LGNUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string WarehouseNumber { get; set; } = string.Empty;

    [XmlElement("LENUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string HandlingUnitId { get; set; } = string.Empty;

    [XmlElement("SQUIT", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string StorageUnitConfirmed { get; set; } = string.Empty;

    [XmlElement("NLPLA", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string? DestinationBin { get; set; }
}

public sealed class WmtocoSendOutboundHuSegment
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("TANUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string TransferOrderNumber { get; set; } = string.Empty;

    [XmlElement("TAPOS", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string TransferOrderItem { get; set; } = string.Empty;

    [XmlElement("VONHU", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string SourceHandlingUnitId { get; set; } = string.Empty;

    [XmlElement("NACHU", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string DestinationHandlingUnitId { get; set; } = string.Empty;

    [XmlElement("HUENT", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string HandlingUnitConfirmed { get; set; } = string.Empty;
}

public sealed class WmtocoSendOutboundHeaderSegment
{
    [XmlAttribute("SEGMENT")]
    public string Segment { get; set; } = "1";

    [XmlElement("LGNUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string WarehouseNumber { get; set; } = string.Empty;

    [XmlElement("TANUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string TransferOrderNumber { get; set; } = string.Empty;

    [XmlElement("E2LTCOI004", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public WmtocoSendOutboundItemSegment Item { get; set; } = new();
}

public sealed class WmtocoSendOutboundItemSegment
{
    [XmlElement("TAPOS", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string TransferOrderItem { get; set; } = string.Empty;

    [XmlElement("LENUM", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string HandlingUnitId { get; set; } = string.Empty;

    [XmlElement("VQUIT", Namespace = WmtocoSendIdoc.TypesNamespace)]
    public string TransferOrderConfirmed { get; set; } = string.Empty;
}
