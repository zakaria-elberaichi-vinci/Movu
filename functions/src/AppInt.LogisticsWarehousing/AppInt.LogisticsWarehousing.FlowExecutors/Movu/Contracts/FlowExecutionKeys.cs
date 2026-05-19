namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;

public static class FlowExecutionKeys
{
    // sap-engine-outbound
    public const string MovuOrderNotificationToSapWmcato = "cdm-in-ordernotification-to-sap-wmcato"; // OrderLine Notification (Cancelled)
    public const string MovuWmtocoToSapWmtoco = "cdm-in-ordernotification-to-sap-wmtoco"; // OrderLine Notification (Finished, Rejected, Processed)
    public const string MovuHandlingUnitNotificationToSapWmtoco = "cdm-in-handlingunitnotification-to-sap-wmtoco"; // HandlingUnit Notification (Discarded)
    // movu-engine-inbound
    public const string MovuInboundRouteNotifications = "movu-notifications-to-cdm"; // Incoming MOVU Webhook Notifications
    //mouv-engine-outbound
    public const string MovuSapOrderToMovuOrder = "sap-out-wmtoid01-to-movu-order"; // Order from SAP to MOVU (Can be a cancel, create/update)
    public const string MovuCancelOrderLine = "movu-cancel-order-line"; // SAP Cancel OrderLine to MOVU
    public const string MovuUpdateHandlingUnitStorageProfile = "movu-update-handlingunit-storageprofile"; // update HU StorageProfile
    public const string MovuHandlingUnitsZsaldi = "movu-handlingunits-zsaldi"; // Request to get handling units from MOVU for stock update or other purposes
}
