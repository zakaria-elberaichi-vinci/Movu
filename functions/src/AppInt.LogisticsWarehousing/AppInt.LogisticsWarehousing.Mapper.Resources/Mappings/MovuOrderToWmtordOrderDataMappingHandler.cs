using System.Globalization;
using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class MovuOrderToWmtordOrderDataMappingHandler : MappingHandlerBase<MovuInboundOrder, MovuWebhookNotificationDocument>
{
    private const string PlaceholderLiteral = "string";
    private const string TransferOrderPrefix = "TO-";

    public override string MappingKey => MappingKeys.MovuOrderConfirmationToSapJsonWmtoco;

    public override Task<MovuWebhookNotificationDocument> HandleAsync(
        MovuInboundOrder input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var notifications = new List<MovuWebhookNotification>();
        var orderIdentifier = SanitizeRequired(input.Id);
        var orderType = ResolveOrderType(input.Type, orderIdentifier);

        if (string.IsNullOrWhiteSpace(orderIdentifier))
        {
            context.AddWarning("Skipped the MOVU order payload because the order id is missing.");
            return Task.FromResult(new MovuWebhookNotificationDocument());
        }

        foreach (var candidate in input.OrderLines ?? [])
        {
            if (!TryMapNotification(input, candidate, orderIdentifier, orderType, context, out var mappedNotification) ||
                mappedNotification is null)
            {
                continue;
            }

            notifications.Add(mappedNotification);
        }

        if (notifications.Count == 0)
        {
            context.AddWarning("The MOVU order payload did not contain any sendable webhook notifications.");
        }

        return Task.FromResult(new MovuWebhookNotificationDocument
        {
            Notifications = notifications
        });
    }

    private static bool TryMapNotification(
        MovuInboundOrder order,
        MovuInboundOrderLine candidate,
        string orderIdentifier,
        string orderType,
        MappingExecutionContext context,
        out MovuWebhookNotification? mappedNotification)
    {
        mappedNotification = null;

        var handlingUnitId = SanitizeRequired(candidate.HandlingUnitId);
        if (string.IsNullOrWhiteSpace(handlingUnitId))
        {
            context.AddWarning($"Skipped MOVU order line '{candidate.Id ?? "<missing>"}' because handlingUnitId is missing.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(orderType))
        {
            context.AddWarning($"Skipped MOVU order line '{candidate.Id ?? "<missing>"}' because the order type could not be resolved.");
            return false;
        }

        var transferOrderNumber = orderType == "Out"
            ? ResolveTransferOrderNumber(candidate.Id, order.Id)
            : null;

        if (orderType == "Out" && string.IsNullOrWhiteSpace(transferOrderNumber))
        {
            context.AddWarning($"Skipped MOVU order line '{candidate.Id ?? "<missing>"}' because no transfer order number could be resolved for an outbound notification.");
            return false;
        }

        mappedNotification = new MovuWebhookNotification
        {
            NotificationsType = FirstNonEmpty(
                ResolveCustomProperty(candidate.CustomProperties, "notificationsType"),
                ResolveCustomProperty(candidate.CustomProperties, "notificationType"),
                ResolveCustomProperty(order.CustomProperties, "notificationsType"),
                ResolveCustomProperty(order.CustomProperties, "notificationType")),
            NotificationsId = FirstNonEmpty(
                ResolveCustomProperty(candidate.CustomProperties, "notificationsId"),
                ResolveCustomProperty(candidate.CustomProperties, "notificationId"),
                ResolveCustomProperty(order.CustomProperties, "notificationsId"),
                ResolveCustomProperty(order.CustomProperties, "notificationId")),
            TimeStamp = FirstNonEmpty(
                ResolveCustomProperty(candidate.CustomProperties, "timeStamp"),
                ResolveCustomProperty(order.CustomProperties, "timeStamp")),
            ContextType = FirstNonEmpty(
                ResolveCustomProperty(candidate.CustomProperties, "contextType"),
                ResolveCustomProperty(order.CustomProperties, "contextType")),
            Payload = new MovuWebhookNotificationPayload
            {
                Id = transferOrderNumber,
                Order = orderIdentifier,
                TerminalId = SanitizeOptional(order.Terminal),
                GateId = SanitizeOptional(candidate.Gate),
                HandlingUnitId = handlingUnitId
            }
        };

        return true;
    }

    private static string? ResolveCustomProperty(Dictionary<string, JsonElement>? properties, string key)
    {
        if (properties is null)
        {
            return null;
        }

        if (!TryGetCaseInsensitive(properties, key, out var value))
        {
            return null;
        }

        return ExtractScalarValue(value);
    }

    private static bool TryGetCaseInsensitive(
        Dictionary<string, JsonElement> values,
        string key,
        out JsonElement value)
    {
        if (values.TryGetValue(key, out value))
        {
            return true;
        }

        foreach (var pair in values)
        {
            if (pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                value = pair.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? ExtractScalarValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            JsonValueKind.String => SanitizeOptional(value.GetString()),
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => bool.TrueString,
            JsonValueKind.False => bool.FalseString,
            JsonValueKind.Object when value.TryGetProperty("root", out var rootValue) => ExtractScalarValue(rootValue),
            _ => SanitizeOptional(value.ToString())
        };
    }

    private static string ResolveOrderType(string? type, string? orderIdentifier)
    {
        if (!string.IsNullOrWhiteSpace(type))
        {
            return type.Trim().StartsWith("in", StringComparison.OrdinalIgnoreCase)
                ? "In"
                : type.Trim().StartsWith("out", StringComparison.OrdinalIgnoreCase)
                    ? "Out"
                    : string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(orderIdentifier))
        {
            return orderIdentifier.Trim().StartsWith("I-", StringComparison.OrdinalIgnoreCase)
                ? "In"
                : orderIdentifier.Trim().StartsWith("O-", StringComparison.OrdinalIgnoreCase)
                    ? "Out"
                    : string.Empty;
        }

        return string.Empty;
    }

    private static string? ResolveTransferOrderNumber(string? lineIdentifier, string? orderIdentifier)
    {
        var candidate = FirstNonEmpty(lineIdentifier, orderIdentifier);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return null;
        }

        var trimmedCandidate = candidate.Trim();
        return trimmedCandidate.StartsWith(TransferOrderPrefix, StringComparison.OrdinalIgnoreCase)
            ? trimmedCandidate[TransferOrderPrefix.Length..]
            : trimmedCandidate;
    }

    private static string SanitizeRequired(string? value)
    {
        return IsPlaceholderValue(value)
            ? string.Empty
            : value!.Trim();
    }

    private static string? SanitizeOptional(string? value)
    {
        return IsPlaceholderValue(value)
            ? null
            : value!.Trim();
    }

    private static bool IsPlaceholderValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ||
            value.Trim().Equals(PlaceholderLiteral, StringComparison.OrdinalIgnoreCase);
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                !value.Trim().Equals(PlaceholderLiteral, StringComparison.OrdinalIgnoreCase))
            {
                return value.Trim();
            }
        }

        return null;
    }
}
