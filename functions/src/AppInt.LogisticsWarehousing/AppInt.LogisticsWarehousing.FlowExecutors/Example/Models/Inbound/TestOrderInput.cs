using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Inbound;

[XmlRoot("Order")]
public sealed class TestOrderInput
{
    public string Id { get; set; } = string.Empty;

    public TestCustomerInput Customer { get; set; } = new();

    public TestItemsInput Items { get; set; } = new();
}

public sealed class TestCustomerInput
{
    public string Name { get; set; } = string.Empty;
}

public sealed class TestItemsInput
{
    [XmlElement("Item")]
    public List<TestItemInput> Item { get; set; } = [];
}

public sealed class TestItemInput
{
    public string Sku { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }
}
