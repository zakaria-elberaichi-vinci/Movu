using System.Reflection;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Mapper.Tests.Support;

internal static class FixtureResourceLoader
{
    public static string LoadText(string resourcePath)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var normalizedPath = resourcePath.Replace('/', '.').Replace('\\', '.');
        var alternatePath = normalizedPath.Replace('-', '_');
        var resourceName = assembly
            .GetManifestResourceNames()
            .Single(name =>
                name.EndsWith(normalizedPath, StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(alternatePath, StringComparison.OrdinalIgnoreCase));

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

internal static class FixtureAssertions
{
    public static void AssertJsonEquivalent(string expectedJson, string actualJson)
    {
        JsonNode.DeepEquals(JsonNode.Parse(expectedJson), JsonNode.Parse(actualJson)).Should().BeTrue();
    }

    public static void AssertXmlEquivalent(string expectedXml, string actualXml)
    {
        XNode.DeepEquals(
            XDocument.Parse(expectedXml, LoadOptions.None),
            XDocument.Parse(actualXml, LoadOptions.None)).Should().BeTrue();
    }
}
