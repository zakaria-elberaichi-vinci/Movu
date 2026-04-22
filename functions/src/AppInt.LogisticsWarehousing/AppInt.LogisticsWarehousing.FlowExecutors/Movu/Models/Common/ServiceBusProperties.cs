namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

public sealed record ServiceBusProperties(
    string Domain,
    string Action,
    string Service,
    string Version,
    string TopicName,
    string MessageType);
