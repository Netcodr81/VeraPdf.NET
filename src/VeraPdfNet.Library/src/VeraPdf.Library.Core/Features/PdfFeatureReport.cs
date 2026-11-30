using System.Text;
using System.Text.Json;
using VeraPdf.Parser.Cos;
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
    IReadOnlyList<PdfAnnotationFeature> Annotations,
    IReadOnlyList<PdfXObjectFeature>? XObjects = null,
    int StructureElementCount = 0)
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

        var xobjects = document.Pages
            .Select(page => page.GetResources(document))
            .Where(resources => resources is not null)
            .SelectMany(resources => resources!.GetXObjectNames()
                .Select(name =>
                {
                    var entries = resources.Dictionary.TryGetValue("XObject", out var xobjectValue)
                        ? document.Reader.ResolveDictionary(xobjectValue)
                        : null;
                    var xobject = entries?.TryGetValue(name, out var value) == true
                        ? document.Reader.ResolveReference(value)
                        : null;
                    var subtype = xobject switch
                    {
                        CosStream stream =>
                            stream.Dictionary.TryGetValue("Subtype", out var streamSubtype) &&
                            streamSubtype is CosName streamName
                                ? streamName.Text
                                : null,
                        CosDictionary dictionary =>
                            dictionary.TryGetValue("Subtype", out var dictionarySubtype) &&
                            dictionarySubtype is CosName dictionaryName
                                ? dictionaryName.Text
                                : null,
                        _ => null
                    };
                    return new PdfXObjectFeature(name, subtype);
                }))
            .DistinctBy(value => (value.Name, value.Subtype))
            .ToArray();

        var structureElementCount = document.Catalog.Structure(document) is { } structure
            ? CountStructureElements(structure.Dictionary, document)
            : 0;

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
            Array.AsReadOnly(annotations),
            Array.AsReadOnly(xobjects),
            structureElementCount);
    }

    private static int CountStructureElements(CosDictionary root, PdfDocument document)
    {
        var count = 0;
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var pending = new Queue<CosDictionary>();
        if (root.TryGetValue("K", out var rootKids))
        {
            var resolvedRootKids = document.Reader.ResolveReference(rootKids);
            if (resolvedRootKids is CosDictionary rootChild)
                pending.Enqueue(rootChild);
            else if (resolvedRootKids is CosArray rootArray)
                foreach (var item in rootArray.Values)
                    if (document.Reader.ResolveDictionary(item) is { } child)
                        pending.Enqueue(child);
        }
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!visited.Add(current))
                continue;
            count++;
            if (!current.TryGetValue("K", out var kidsValue))
                continue;
            var resolved = document.Reader.ResolveReference(kidsValue);
            if (resolved is CosDictionary dictionary)
                pending.Enqueue(dictionary);
            else if (resolved is CosArray array)
                foreach (var item in array.Values)
                    if (document.Reader.ResolveDictionary(item) is { } child)
                        pending.Enqueue(child);
        }
        return count;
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
        xml.AppendLine("  <structure>");
        xml.AppendLine($"    <elementCount>{StructureElementCount}</elementCount>");
        xml.AppendLine("  </structure>");
        xml.AppendLine("  <xobjects>");
        foreach (var xobject in XObjects ?? [])
        {
            xml.AppendLine("    <xobject>");
            xml.AppendLine($"      <name>{System.Security.SecurityElement.Escape(xobject.Name)}</name>");
            if (xobject.Subtype is not null)
                xml.AppendLine($"      <subtype>{System.Security.SecurityElement.Escape(xobject.Subtype)}</subtype>");
            xml.AppendLine("    </xobject>");
        }
        xml.AppendLine("  </xobjects>");
        xml.AppendLine("</pdfFeatures>");
        return xml.ToString();
    }

    public string ToJson()
    {
        var dto = new
        {
            pdfVersion = PdfVersion,
            pageCount = PageCount,
            containsCatalogMetadata = ContainsCatalogMetadata,
            containsStructureTree = ContainsStructureTree,
            containsOptionalContent = ContainsOptionalContent,
            containsCatalogAdditionalActions = ContainsCatalogAdditionalActions,
            containsCatalogLanguages = ContainsCatalogLanguages,
            mediaBoxOrientations = MediaBoxOrientations,
            fonts = Fonts,
            annotations = Annotations,
            xobjects = XObjects ?? [],
            structureElementCount = StructureElementCount
        };
        return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
    }
}

public sealed record PdfFontFeature(string Name, string? BaseName, string? Subtype);
public sealed record PdfAnnotationFeature(string? Subtype, long? Flags, double? CA);
public sealed record PdfXObjectFeature(string Name, string? Subtype);
