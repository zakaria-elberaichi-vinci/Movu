using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using System.Xml.Serialization;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Results;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Example.Handlers;

public sealed class XsltTransformationTestFlowExecutionHandler(IXsltTransformationService xsltTransformationService) : FlowInputHandlerBase<TestOrderInput, XsltTransformationTestFlowResult>
{
    public override string FlowKey => ExampleFlowExecutionKeys.XsltTransformationTest;
    public override string DisplayName => "Test XSLT transformation via DI";
    public override string Version => "1.0.0";

    public override async Task<XsltTransformationTestFlowResult> HandleAsync(TestOrderInput input, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
       
        AddTrackedProperties(input, context);
        
        context.AddTrace("Received XML input for XSLT transformation test", data: new Dictionary<string, string> { ["orderId"] = input.Id, ["customerName"] = input.Customer?.Name ?? string.Empty, ["itemCount"] = (input.Items?.Item?.Count ?? 0).ToString(CultureInfo.InvariantCulture) });
        
        var xsltContent = await LoadEmbeddedXsltAsync(cancellationToken);
        context.AddTrace("Loaded embedded XSLT stylesheet", data: new Dictionary<string, string> { ["xsltLength"] = xsltContent.Length.ToString() });
        
        var transformedXml = await xsltTransformationService.TransformAsync(input, xsltContent, cancellationToken);
        var transformedXmlString = transformedXml.ToString(SaveOptions.None);
        
        context.AddTrace("XSLT transformation completed successfully", data: new Dictionary<string, string> { ["outputLength"] = transformedXmlString.Length.ToString() });
        context.StoreArtifact("transformedXml", transformedXmlString, "application/xml");
        return new XsltTransformationTestFlowResult { Success = true, TransformedXml = transformedXmlString, ExecutedAtUtc = executedAtUtc };
    }

    private void AddTrackedProperties(TestOrderInput input, FlowExecutionContext context)
    {
        context.SetTrackedProperties(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["flowKey"] = FlowKey,
            ["BusinessProcessIdType1"] = "flowKey",
            ["BusinessProcessId1"] = FlowKey,
            ["BusinessProcessIdType2"] = "testType",
            ["BusinessProcessId2"] = "xslt-transformation",
            ["BusinessProcessIdType3"] = "orderId",
            ["BusinessProcessId3"] = input.Id
        });
    }

    private static async Task<string> LoadEmbeddedXsltAsync(CancellationToken cancellationToken)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = "AppInt.LogisticsWarehousing.FlowExecutors.Example.Transformations.TestOrderTransform.xslt";
        await using var stream = assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
