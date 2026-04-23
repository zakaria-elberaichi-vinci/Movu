namespace AppInt.LogisticsWarehousing.Tests.Support;

internal static class FixtureTemplateRenderer
{
    public static string Render(string templatePath, params (string Token, string Value)[] replacements)
    {
        var content = FixtureResourceLoader.LoadText(templatePath);

        foreach (var (token, value) in replacements)
        {
            content = content.Replace($"{{{{{token}}}}}", value, StringComparison.Ordinal);
        }

        return content;
    }
}
