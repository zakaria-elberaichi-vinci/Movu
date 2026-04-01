using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed record WmtocoWebhookResult(
    string MessageType,
    string BasicType,
    IReadOnlyList<WmtocoTransferOrderConfirmation> Confirmations);

public sealed record WmtocoTransferOrderConfirmation(
    [property: JsonPropertyName("E1LTCOX")] WmtocoStorageUnitConfirmationSegment? E1LTCOX,
    [property: JsonPropertyName("E1LCOHU")] WmtocoHuDataSegment? E1LCOHU,
    [property: JsonPropertyName("E1LTCOH")] WmtocoTransferOrderHeaderSegment? E1LTCOH,
    [property: JsonPropertyName("E1LTCOI")] WmtocoTransferOrderItemSegment? E1LTCOI);

public sealed record WmtocoStorageUnitConfirmationSegment(
    [property: JsonPropertyName("LGNUM")] string LGNUM,
    [property: JsonPropertyName("LENUM")] string LENUM,
    [property: JsonPropertyName("SQUIT")] string SQUIT,
    [property: JsonPropertyName("NLPLA")] string? NLPLA);

public sealed record WmtocoHuDataSegment(
    [property: JsonPropertyName("TANUM")] string TANUM,
    [property: JsonPropertyName("TAPOS")] string TAPOS,
    [property: JsonPropertyName("VONHU")] string VONHU,
    [property: JsonPropertyName("NACHU")] string NACHU,
    [property: JsonPropertyName("HUENT")] string HUENT);

public sealed record WmtocoTransferOrderHeaderSegment(
    [property: JsonPropertyName("LGNUM")] string LGNUM,
    [property: JsonPropertyName("TANUM")] string TANUM);

public sealed record WmtocoTransferOrderItemSegment(
    [property: JsonPropertyName("TAPOS")] string TAPOS,
    [property: JsonPropertyName("LENUM")] string LENUM,
    [property: JsonPropertyName("VQUIT")] string VQUIT);
