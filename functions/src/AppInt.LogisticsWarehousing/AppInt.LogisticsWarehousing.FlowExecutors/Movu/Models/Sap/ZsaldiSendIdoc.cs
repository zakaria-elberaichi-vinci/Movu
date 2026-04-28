using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;

[XmlRoot("Send", Namespace = SendNamespace)]
public sealed class ZsaldiSendIdoc
{
    public const string SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/ZSALDI01//750/Send";
    public const string TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/ZSALDI01//750";
    public const string CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    [XmlElement("idocData", Namespace = SendNamespace)]
    public ZsaldiSendIdocData IdocData { get; set; } = new();
}

public sealed class ZsaldiSendIdocData
{
    [XmlElement("EDI_DC40", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public ZsaldiSendControlRecord ControlRecord { get; set; } = new();

    [XmlElement("ZZSALDI01000", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public List<ZsaldiSendInventorySegment> Segments { get; set; } = [];
}

public sealed class ZsaldiSendControlRecord
{
    [XmlElement("TABNAM", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string TabNam { get; set; } = string.Empty;

    [XmlElement("MANDT", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string Mandt { get; set; } = string.Empty;

    [XmlElement("DOCNUM", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string DocNum { get; set; } = string.Empty;

    [XmlElement("DIRECT", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string Direct { get; set; } = string.Empty;

    [XmlElement("IDOCTYP", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string IdocType { get; set; } = string.Empty;

    [XmlElement("MESTYP", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string MessageType { get; set; } = string.Empty;

    [XmlElement("STDMES", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string StandardMessageType { get; set; } = string.Empty;

    [XmlElement("SNDPRT", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string SenderPartnerType { get; set; } = string.Empty;

    [XmlElement("SNDPRN", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string SenderPartner { get; set; } = string.Empty;

    [XmlElement("SNDPOR", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string SenderPort { get; set; } = string.Empty;

    [XmlElement("RCVPOR", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string ReceiverPort { get; set; } = string.Empty;

    [XmlElement("RCVPRT", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string ReceiverPartnerType { get; set; } = string.Empty;

    [XmlElement("RCVPRN", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string ReceiverPartner { get; set; } = string.Empty;

    [XmlElement("CREDAT", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string CreatedOn { get; set; } = string.Empty;

    [XmlElement("CRETIM", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string CreatedAt { get; set; } = string.Empty;

    [XmlElement("REFMES", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string ReferenceMessage { get; set; } = string.Empty;

    [XmlElement("ARCKEY", Namespace = ZsaldiSendIdoc.CommonNamespace)]
    public string ArchiveKey { get; set; } = string.Empty;
}

public sealed class ZsaldiSendInventorySegment
{
    [XmlElement("DATAHEADERCOLUMN_DOCNUM", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string DataHeaderColumnDocNum { get; set; } = string.Empty;

    [XmlElement("WERKS", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Werks { get; set; } = string.Empty;

    [XmlElement("LGORT", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Lgort { get; set; } = string.Empty;

    [XmlElement("MATNR", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Matnr { get; set; } = string.Empty;

    [XmlElement("CHARG", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Charg { get; set; } = string.Empty;

    [XmlElement("LICHA", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Licha { get; set; } = string.Empty;

    [XmlElement("VFDAT", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Vfdat { get; set; } = string.Empty;

    [XmlElement("EXIDV", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string ExIdv { get; set; } = string.Empty;

    [XmlElement("ALTME", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Altme { get; set; } = string.Empty;

    [XmlElement("CLABS", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Clabs { get; set; } = string.Empty;

    [XmlElement("CINSM", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Cinsm { get; set; } = string.Empty;

    [XmlElement("SPEME", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Speme { get; set; } = string.Empty;

    [XmlElement("ERDAT", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Erdat { get; set; } = string.Empty;

    [XmlElement("ERZET", Namespace = ZsaldiSendIdoc.TypesNamespace)]
    public string Erzet { get; set; } = string.Empty;
}
