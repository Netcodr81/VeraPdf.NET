using System.Text;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Features;

public sealed record PdfFeatureReport(
    double PdfVersion,
    int PageCount,
    bool ContainsCatalogMetadata,
    bool ContainsStructureTree,
    bool ContainsOptionalContent,
    bool ContainsCatalogAdditionalActions,
    bool ContainsCatalogLanguages,
    IReadOnlyList<string> MediaBoxOrientations,
    IReadOnlyList<PdfFontFeature> Fonts,
    IReadOnlyList<PdfAnnotationFeature> Annotations)
{
    public static PdfFeatureReport Extract(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var pageOrientations = document.Pages
            .Select(page =>
            {
                var box = page.GetMediaBox(document);
                if (box is null || box.Length < 4)
                    return "Unknown";
                var width = box[2] - box[0];
                var height = box[3] - box[1];
                return Math.Abs(width - height) < 0.0001
                    ? "Square"
                    : width > height ? "Landscape" : "Portrait";
            })
            .ToArray();

        var fonts = document.Pages
            .Select(page => page.GetResources(document))
            .Where(resources => resources is not null)
            .SelectMany(resources => resources!.GetFontNames()
                .Select(name =>
                {
                    var font = resources.GetFont(name, document);
                    return font is null
                        ? new PdfFontFeature(name, null, null)
                        : new PdfFontFeature(name, font.BaseFont, font.Subtype);
                }))
            .DistinctBy(font => (font.Name, font.BaseName, font.Subtype))
            .ToArray();

        var annotations = document.Pages
            .SelectMany(page => page.GetAnnotations(document))
            .Select(annotation => new PdfAnnotationFeature(
                annotation.GetName("Subtype"),
                annotation.GetInteger("F"),
                annotation.GetReal("CA")))
            .ToArray();

        var catalog = document.Catalog.Dictionary;
        return new PdfFeatureReport(
            document.Reader.PdfVersion,
            document.PageCount,
            document.Catalog.Metadata(document) is not null,
            document.Catalog.Structure(document) is not null,
            catalog.TryGetValue("OCProperties", out _),
            catalog.TryGetValue("AA", out _),
            catalog.TryGetValue("Lang", out _),
            Array.AsReadOnly(pageOrientations),
            Array.AsReadOnly(fonts),
            Array.AsReadOnly(annotations));
    }

    public string ToXml()
    {
        var xml = new StringBuilder();
        xml.AppendLine("<pdfFeatures>");
        xml.AppendLine($"  <pdfVersion>{PdfVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)}</pdfVersion>");
        xml.AppendLine($"  <pageCount>{PageCount}</pageCount>");
        xml.AppendLine($"  <containsCatalogMetadata>{ContainsCatalogMetadata}</containsCatalogMetadata>");
        xml.AppendLine($"  <containsStructureTree>{ContainsStructureTree}</containsStructureTree>");
        xml.AppendLine($"  <containsOptionalContent>{ContainsOptionalContent}</containsOptionalContent>");
        xml.AppendLine($"  <containsCatalogAdditionalActions>{ContainsCatalogAdditionalActions}</containsCatalogAdditionalActions>");
        xml.AppendLine($"  <containsCatalogLanguages>{ContainsCatalogLanguages}</containsCatalogLanguages>");
        xml.AppendLine("  <pageOrientations>");
        foreach (var orientation in MediaBoxOrientations)
            xml.AppendLine($"    <orientation>{System.Security.SecurityElement.Escape(orientation)}</orientation>");
        xml.AppendLine("  </pageOrientations>");
        xml.AppendLine("  <fonts>");
        foreach (var font in Fonts)
        {
            xml.AppendLine("    <font>");
            xml.AppendLine($"      <name>{System.Security.SecurityElement.Escape(font.Name)}</name>");
            if (font.BaseName is not null)
                xml.AppendLine($"      <baseName>{System.Security.SecurityElement.Escape(font.BaseName)}</baseName>");
            if (font.Subtype is not null)
                xml.AppendLine($"      <subtype>{System.Security.SecurityElement.Escape(font.Subtype)}</subtype>");
            xml.AppendLine("    </font>");
        }
        xml.AppendLine("  </fonts>");
        xml.AppendLine("  <annotations>");
        foreach (var annotation in Annotations)
        {
            xml.AppendLine("    <annotation>");
            if (annotation.Subtype is not null)
                xml.AppendLine($"      <subtype>{System.Security.SecurityElement.Escape(annotation.Subtype)}</subtype>");
            if (annotation.Flags is long flags)
                xml.AppendLine($"      <flags>{flags}</flags>");
            if (annotation.CA is double ca)
                xml.AppendLine($"      <ca>{ca.ToString(System.Globalization.CultureInfo.InvariantCulture)}</ca>");
            xml.AppendLine("    </annotation>");
        }
        xml.AppendLine("  </annotations>");
        xml.AppendLine("</pdfFeatures>");
        return xml.ToString();
    }
}

public sealed record PdfFontFeature(string Name, string? BaseName, string? Subtype);
public sealed record PdfAnnotationFeature(string? Subtype, long? Flags, double? CA);
