namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;

public static class FlowExecutionKeys
{
    public const string MovuInboundRouteNotifications = "movu-notifications-to-cdm";
    public const string MovuSapOrderToMovuOrder = "sap-out-wmtoid01-to-movu-order";
    public const string MovuCancelOrderLine = "movu-cancel-order-line";
    public const string MovuUpdateHandlingUnitStorageProfile = "movu-update-handlingunit-storageprofile";
    public const string MovuHandlingUnitsZsaldi = "movu-handlingunits-zsaldi";
    public const string MovuWmtocoToSapWmtoco = "cdm-in-ordernotification-to-sap-wmtoco";
    public const string MovuHandlingUnitNotificationToSapWmtoco = "cdm-in-handlingunitnotification-to-sap-wmtoco";
    public const string MovuOrderNotificationToSapWmca = "cdm-in-ordernotification-to-sap-wmca"; //for OrderLineCancelled
}
