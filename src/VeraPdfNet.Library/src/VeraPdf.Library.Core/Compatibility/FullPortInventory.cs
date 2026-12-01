using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using VeraPdf.Library.Profiles;

namespace VeraPdf.Library.Compatibility;

public enum CompatibilityStatus
{
    Complete,
    Partial,
    Missing,
    IntentionallyDifferent
}

public sealed record CompatibilityObjectEntry(
    string ObjectName,
    CompatibilityStatus Status,
    int RuleCount,
    IReadOwner[] Profiles);

public sealed record IReadOwner(string Profile, string Flavour);

public sealed record CompatibilityProfileEntry(
    string Name,
    string? Flavour,
    int RuleCount,
    int VariableCount);

public sealed record CompatibilityWorkstreamEntry(
    string Name,
    CompatibilityStatus Status,
    string Owner,
    string ExitCriterion);

public sealed record ReferenceComponentEntry(
    string Name,
    int JavaSourceCount,
    CompatibilityStatus Status,
    string DotNetScope);

public sealed record FullPortInventoryEntry(
    string ReferenceSnapshot,
    int ProfileCount,
    int RuleCount,
    int ObjectFamilyCount,
    IReadOnlyList<CompatibilityProfileEntry> Profiles,
    IReadOnlyList<CompatibilityObjectEntry> Objects,
    IReadOnlyList<string> ExecutableObjectNames,
    IReadOnlyList<string> MissingExecutableObjectNames,
    IReadOnlyList<ReferenceComponentEntry> ReferenceComponents,
    IReadOnlyList<CompatibilityWorkstreamEntry> Workstreams);

public static class FullPortInventory
{
    private static readonly HashSet<string> CompleteObjects = new(StringComparer.Ordinal)
    {
        "CosDocument", "CosTrailer", "CosString", "CosStream", "CosFilter",
        "CosName", "CosArray", "CosDict", "CosIndirect", "CosInteger", "CosReal",
        "CosBoolean", "CosNull",
        "PDDocument", "PDPage", "PDResources", "PDContentStream", "PDAnnot",
        "PDFont", "PDMetadata", "PDStructTreeRoot",
        "MainXMPPackage", "XMPPackage", "XMPProperty",
        "ExtensionSchemasContainer", "ExtensionSchemaDefinition",
        "ExtensionSchemaProperty", "ExtensionSchemaValueType", "ExtensionSchemaField"
    };

    private static readonly HashSet<string> PartialObjects = new(StringComparer.Ordinal)
    {
        "PDFont", "PDType1Font", "PDTrueTypeFont", "PDXObject", "PDXImage", "PDXForm",
        "PDFAIdentification", "PDFUAIdentification",
        "SEMarkedContent",
        "SEMarkedContent",
        "PDStructElem", "PDStructTreeRoot", "SEDocument", "SEDocumentFragment",
        "SEArtifact", "SEPart", "SEDiv", "SEP", "SEH", "SEHn", "SESpan",
        "SEL", "SELI", "SELbl", "SELBody", "SETable", "SETableCell", "SETD",
        "SETH", "SETR", "SETHead", "SETBody", "SETFoot", "SECaption",
        "SEFigure", "SEFormula", "SECode", "SEQuote", "SELink", "SEAnnot",
        "SEAside", "SEIndex", "SENonStruct", "SENonStandard",
        "CosXRef", "CosInfo", "CosFileSpecification", "CosTextString", "CosUnicodeName",
        "CosBBox", "CosBM", "CosLang", "CosRenderingIntent", "CosIIFilter",
        "PDAcroForm", "PDCIDFont", "PDCMap", "PDType0Font", "PDType1Font",
        "PDTrueTypeFont", "PDSimpleFont", "PDLinkAnnot", "PDMarkupAnnot",
        "PDStructElem", "PDOutputIntent", "PDXObject", "PDXImage", "PDInlineImage",
        "PDFormField", "PDWidgetAnnot", "PDImageXObject",
        "JPEG2000", "Glyph", "TrueTypeFontProgram", "ICCInputProfile",
        "ICCOutputProfile", "PDFUAIdentification", "PDFAIdentification"
    };

    public static FullPortInventoryEntry Build()
    {
        var profiles = new List<CompatibilityProfileEntry>();
        var objectCounts = new Dictionary<string, (int Count, List<IReadOwner> Owners)>(StringComparer.Ordinal);

        foreach (var name in BuiltInProfiles.Names)
        {
            var profile = BuiltInProfiles.Read(name);
            profiles.Add(new CompatibilityProfileEntry(name, profile.Flavour,
                profile.Rules.Count, profile.Variables.Count));
            foreach (var rule in profile.Rules)
            {
                if (!objectCounts.TryGetValue(rule.Object, out var entry))
                {
                    entry = (0, []);
                    objectCounts[rule.Object] = entry;
                }
                entry.Count++;
                entry.Owners.Add(new IReadOwner(name, profile.Flavour ?? ""));
                objectCounts[rule.Object] = entry;
            }
        }

        var objects = objectCounts
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item =>
            {
                var status = CompleteObjects.Contains(item.Key)
                    ? CompatibilityStatus.Complete
                    : PartialObjects.Contains(item.Key)
                        ? CompatibilityStatus.Partial
                        : CompatibilityStatus.Missing;
                return new CompatibilityObjectEntry(
                    item.Key,
                    status,
                    item.Value.Count,
                    item.Value.Owners.ToArray());
            })
            .ToArray();

        var executableObjectNames = new[]
        {
            "CosDocument", "CosTrailer", "PDDocument", "PDPage", "PDAnnot",
            "PDContentStream", "PDResources", "PDStructElem", "PDStructTreeRoot",
            "MainXMPPackage", "XMPPackage",
            "PDFAIdentification", "PDFUAIdentification",
            "PDFont", "PDType1Font", "PDTrueTypeFont", "PDXObject", "PDXImage", "PDXForm",
            "SEDocument", "SEDocumentFragment", "SEPart", "SEDiv", "SEP", "SEH",
            "SEHn", "SESpan", "SETable", "SETableCell", "SETD", "SETH", "SETR",
            "SETHead", "SETBody", "SETFoot", "SECaption", "SEFigure", "SEFormula",
            "SECode", "SEQuote", "SELink", "SEAnnot", "SEAside", "SEIndex",
            "SENonStruct", "SENonStandard", "SEL", "SELI", "SELbl", "SELBody"
        }.ToArray();
        var missingExecutableNames = objectCounts.Keys
            .Where(name => !executableObjectNames.Contains(name, StringComparer.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var referenceComponents = Array.AsReadOnly(new[]
        {
            new ReferenceComponentEntry("library-integration core", 299, CompatibilityStatus.Partial, "VeraPdf.Library.Core"),
            new ReferenceComponentEntry("library-integration xmp-core", 52, CompatibilityStatus.Partial, "VeraPdf.Library.Core/Xmp"),
            new ReferenceComponentEntry("validation-model", 312, CompatibilityStatus.Partial, "VeraPdf.Library.Core/Validation"),
            new ReferenceComponentEntry("feature-reporting", 26, CompatibilityStatus.Partial, "VeraPdf.Library.Core/Features"),
            new ReferenceComponentEntry("metadata-fixer", 10, CompatibilityStatus.Partial, "VeraPdf.Library.Core/Metadata"),
            new ReferenceComponentEntry("wcag-validation", 102, CompatibilityStatus.Partial,
                "Native structure/annotation validation and explicit-color contrast only")
        });
        var workstreams = Array.AsReadOnly(new[]
        {
            NewWorkstream("Freeze compatibility inventory", CompatibilityStatus.Complete, "Library",
                "Every reference item has a status, owner and testable exit criterion."),
            NewWorkstream("Complete parser and security behavior", CompatibilityStatus.Partial, "Parser",
                "Differential and malformed fixtures cover validation-blocking parser categories."),
            NewWorkstream("Complete model-contract adapters", CompatibilityStatus.Partial, "Model",
                "Every bundled-profile model property and link has adapter coverage."),
            NewWorkstream("Replace bounded expression evaluator", CompatibilityStatus.Partial, "Library",
                "Every supported profile expression has bounded differential coverage."),
            NewWorkstream("Complete profile and rule processing", CompatibilityStatus.Partial, "Library",
                "Supported profile rules execute through a complete model traversal."),
            NewWorkstream("Complete XMP and repair dependencies", CompatibilityStatus.Partial, "Library",
                "Representative and malformed XMP and repair fixtures pass natively."),
            NewWorkstream("Complete PDF/UA and WTPDF/WCAG validation", CompatibilityStatus.Partial, "Library",
                "Native supported accessibility rules execute with representative reference outcomes."),
            NewWorkstream("Complete feature/report/processing integrations", CompatibilityStatus.Partial, "Library",
                "Feature and processing work has implementation, fixtures and reports."),
            NewWorkstream("Run corpus and release gates", CompatibilityStatus.Partial, "Release",
                "Native corpus, package resources and platforms pass release gates.")
        });

        return new FullPortInventoryEntry(
            "1190d874f084864fd23dc145fc44e55e36b20c52",
            profiles.Count,
            objects.Sum(item => item.RuleCount),
            objects.Length,
            Array.AsReadOnly(profiles.ToArray()),
            Array.AsReadOnly(objects),
            Array.AsReadOnly(executableObjectNames),
            Array.AsReadOnly(missingExecutableNames),
            referenceComponents,
            workstreams);
    }

    private static CompatibilityWorkstreamEntry NewWorkstream(
        string name,
        CompatibilityStatus status,
        string owner,
        string exitCriterion) =>
        new(name, status, owner, exitCriterion);

    public static string ToJson()
    {
        var inventory = Build();
        return JsonSerializer.Serialize(inventory, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        });
    }
}
