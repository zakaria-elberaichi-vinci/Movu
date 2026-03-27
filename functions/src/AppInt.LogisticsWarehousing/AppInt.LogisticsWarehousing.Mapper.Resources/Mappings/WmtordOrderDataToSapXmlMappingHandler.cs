using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class WmtordOrderDataToSapXmlMappingHandler : MappingHandlerBase<WmtordOrderDataDocument, XDocument>
{
    public override string MappingKey => MappingKeys.WmtordOrderDataToSapXml;

    public override Task<XDocument> HandleAsync(
        WmtordOrderDataDocument input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var header = new XElement("E1LTORH",
            new XElement("TANUM", input.Header.Tanum),
            new XElement("BETYP", input.Header.Betyp),
            new XElement("LZNUM", input.Header.Lznum),
            new XElement("TAPRI", input.Header.Tapri),
            new XElement("BENUM", input.Header.Benum));

        AddOptional(header, "REFNR", input.Header.Refnr);
        AddOptional(header, "PLDAT", input.Header.Pldat);
        AddOptional(header, "PZEIT", input.Header.Pzeit);

        foreach (var line in input.Lines)
        {
            var lineElement = new XElement("E1LTORI",
                new XElement("TAPOS", line.Tapos),
                new XElement("MATNR", line.Matnr),
                new XElement("CHARG", line.Charg),
                new XElement("LETYP", line.Letyp));

            AddOptional(lineElement, "NLENR", line.Nlenr);
            AddOptional(lineElement, "LGTOR", line.Lgtor);
            AddOptional(lineElement, "BESTQ", line.Bestq);
            AddOptional(lineElement, "NSOLA", line.Nsola);
            AddOptional(lineElement, "VFDAT", line.Vfdat);

            if (line.Z1ltori is not null &&
                (!string.IsNullOrWhiteSpace(line.Z1ltori.Ntgew) ||
                 !string.IsNullOrWhiteSpace(line.Z1ltori.Brgew) ||
                 !string.IsNullOrWhiteSpace(line.Z1ltori.PalCount)))
            {
                var metrics = new XElement("Z1LTORI");
                AddOptional(metrics, "NTGEW", line.Z1ltori.Ntgew);
                AddOptional(metrics, "BRGEW", line.Z1ltori.Brgew);
                AddOptional(metrics, "PAL_COUNT", line.Z1ltori.PalCount);
                lineElement.Add(metrics);
            }

            foreach (var classification in line.ZmatmasClaf)
            {
                lineElement.Add(new XElement("ZMATMAS_CLAF",
                    new XElement("ATNAM", classification.Atnam),
                    new XElement("AUSP1", classification.Ausp1)));
            }

            foreach (var storageCategory in line.Z1movuStcat)
            {
                var storageCategoryElement = new XElement("Z1MOVU_STCAT");
                AddOptional(storageCategoryElement, "MOV_CRTYP", storageCategory.MovCrtyp);
                AddOptional(storageCategoryElement, "MOV_STCAT", storageCategory.MovStcat);
                AddOptional(storageCategoryElement, "MOV_CPROP", storageCategory.MovCprop);
                lineElement.Add(storageCategoryElement);
            }

            header.Add(lineElement);
        }

        return Task.FromResult(new XDocument(
            new XElement("ZWMTOID01_EWMS",
                new XElement("IDOC", header))));
    }

    private static void AddOptional(XElement parent, string elementName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        parent.Add(new XElement(elementName, value));
    }
}
