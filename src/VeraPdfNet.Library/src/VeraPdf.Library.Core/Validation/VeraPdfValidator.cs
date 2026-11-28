using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation.Gf.Model.Cos;
using VeraPdf.Library.Validation.Gf.Model.Pd;
using VeraPdf.Library.Validation.Gf.Model.Xmp;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.PDLayer;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Validation;

public static class VeraPdfValidator
{
    public static ValidationResult Validate(Stream pdf, ValidationProfile profile, ValidatorConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(profile);
        configuration ??= new ValidatorConfiguration();
        using var copy = new MemoryStream();
        pdf.CopyTo(copy);
        var bytes = copy.ToArray();
        using var document = PdfDocument.Open(new MemoryStream(bytes), leaveOpen: false);
        return Validate(document, bytes, profile, configuration);
    }

    public static ValidationResult Validate(PdfDocument document, byte[] pdfBytes, ValidationProfile profile,
        ValidatorConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pdfBytes);
        ArgumentNullException.ThrowIfNull(profile);
        configuration ??= new ValidatorConfiguration();

        var cosDocument = CosDocumentModelAdapter.FromPdf(document.Reader, pdfBytes);
        var cosTrailer = CosTrailerModelAdapter.FromParserValue(document.Reader.Trailer, document.Reader);
        var pdDocument = PdDocumentModelAdapter.FromParserValue(document);

        var variables = profile.Variables.ToDictionary(
            variable => variable.Name,
            variable => (object?)variable.Value ?? variable.DefaultValue,
            StringComparer.Ordinal);

        var assertions = new List<TestAssertion>();
        var failedChecks = new Dictionary<RuleId, int>();
        var total = 0;
        var anyFailure = false;
        var ordinal = 0;

        foreach (var rule in profile.Rules
                     .Where(rule => rule.Deferred != true)
                     .Concat(profile.Rules.Where(rule => rule.Deferred == true)))
        {
            var contexts = CreateContexts(rule.Object, document, cosDocument, cosTrailer, pdDocument);
            if (contexts.Count == 0)
            {
                contexts = [null!];
            }
            var ruleVariables = new Dictionary<string, object?>(variables, StringComparer.Ordinal);
            foreach (var variable in profile.GetVariablesByObject(rule.Object))
            {
                ruleVariables[variable.Name] = ParseVariableValue(variable.Value ?? variable.DefaultValue);
            }

            foreach (var context in contexts)
            {
                if (configuration.MaxFails >= 0 && failedChecks.Values.Sum() >= configuration.MaxFails)
                    break;

                total++;
                AssertionStatus status;
                string? message = null;
                List<EvaluatedErrorArgument>? arguments = null;

                if (context is null)
                {
                    status = AssertionStatus.Unknown;
                    message = $"No native model adapter is available for object '{rule.Object}'.";
                    anyFailure = true;
                }
                else
                {
                    try
                    {
                        status = RuleExpressionEvaluator.Evaluate(rule.Test ?? "false", context, ruleVariables)
                            ? AssertionStatus.Passed
                            : AssertionStatus.Failed;
                    }
                    catch (NotSupportedException exception)
                    {
                        status = AssertionStatus.Unknown;
                        message = exception.Message;
                        anyFailure = true;
                    }
                    catch (Exception exception) when (exception is DivideByZeroException or OverflowException)
                    {
                        status = AssertionStatus.Unknown;
                        message = exception.Message;
                        anyFailure = true;
                    }

                    if (status == AssertionStatus.Failed)
                    {
                        anyFailure = true;
                        failedChecks[rule.Id] = failedChecks.GetValueOrDefault(rule.Id) + 1;
                        arguments = rule.Error?.Arguments
                            .Select(argument =>
                            {
                                string? value = null;
                                try
                                {
                                    var evaluated = RuleExpressionEvaluator.Evaluate(argument.Expression, context, ruleVariables);
                                    value = evaluated.ToString();
                                }
                                catch
                                {
                                    value = null;
                                }
                                return new EvaluatedErrorArgument(argument.Expression, argument.Name, value);
                            })
                            .ToList();
                    }
                }

                if (status == AssertionStatus.Passed && !configuration.RecordPasses)
                    continue;

                var displayedCount = configuration.MaxDisplayedFailedChecks;
                if (status == AssertionStatus.Failed &&
                    displayedCount >= 0 &&
                    failedChecks[rule.Id] > displayedCount)
                    continue;

                assertions.Add(new TestAssertion(
                    ordinal++,
                    rule.Id,
                    status,
                    message,
                    null,
                    rule.Object,
                    status == AssertionStatus.Failed ? rule.Error?.Message : null,
                    arguments));
            }
        }

        var isCompliant = !anyFailure && assertions.All(assertion => assertion.Status == AssertionStatus.Passed);
        return new ValidationResult(profile, assertions, isCompliant, total, JobEndStatus.Normal,
            failedChecks.Count == 0 ? null : failedChecks);
    }

    private static object? ParseVariableValue(string? value)
    {
        if (value is null)
            return null;
        if (string.Equals(value, "null", StringComparison.OrdinalIgnoreCase))
            return null;
        if (bool.TryParse(value, out var boolean))
            return boolean;
        if (long.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var integer))
            return integer;
        if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var real))
            return real;
        return value;
    }

    private static List<IModelObject> CreateContexts(
        string objectName,
        PdfDocument document,
        IModelObject cosDocument,
        IModelObject cosTrailer,
        IModelObject pdDocument)
    {
        return objectName switch
        {
            "CosDocument" => [cosDocument],
            "CosTrailer" => [cosTrailer],
            "CosDict" or "CosArray" or "CosStream" or "CosIndirect" or "CosName"
                or "CosInteger" or "CosReal" or "CosString" or "CosBool" or "CosNull"
                or "CosFilter" or "CosIIFilter" or "CosTextString" or "CosUnicodeName"
                or "CosLang" or "CosBM" or "CosRenderingIntent" or "CosBBox"
                or "CosAlt" =>
                CreateCosContexts(objectName, document),
            "PDDocument" => [pdDocument],
            "OutputIntents" => pdDocument is PdDocumentModelAdapter documentAdapter
                ? documentAdapter.GetLinkedObjects("outputIntents").ToList()
                : [],
            "PDEncryption" => GetEncryptionContexts(document),
            "PDPage" => document.Pages
                .Select((page, index) => (IModelObject)new PdPageModelAdapter(page, document, index))
                .ToList(),
            "PDAnnot" => document.Pages
                .SelectMany(page => page.GetAnnotations(document))
                .Select(annotation => (IModelObject)new PdAnnotModelAdapter(annotation, document))
                .ToList(),
            "PDLinkAnnot" => document.Pages
                .SelectMany(page => page.GetAnnotations(document))
                .Where(annotation => annotation.GetName("Subtype") == "Link")
                .Select(annotation => (IModelObject)new PdLinkAnnotModelAdapter(annotation, document))
                .ToList(),
            "PDDestination" => document.Pages
                .SelectMany(page => page.GetAnnotations(document))
                .Where(annotation => annotation.GetName("Subtype") == "Link")
                .Select(annotation => new PdLinkAnnotModelAdapter(annotation, document))
                .SelectMany(link => link.GetLinkedObjects("Dest"))
                .ToList(),
            "PDContentStream" => document.Pages
                .SelectMany(page => page.GetContents(document))
                .Select(stream => (IModelObject)new PdContentStreamModelAdapter(stream))
                .ToList(),
            "PDInlineImage" => document.Pages
                .SelectMany(page => page.GetContents(document))
                .Select(stream => new PdContentStreamModelAdapter(stream))
                .SelectMany(stream => stream.GetLinkedObjects("inlineImages"))
                .ToList(),
            "PDResources" => document.Pages
                .Select(page => page.GetResources(document))
                .Where(resources => resources is not null)
                .Select(resources => (IModelObject)new PdResourcesModelAdapter(resources!, document))
                .ToList(),
            "PDFont" or "PDType1Font" or "PDTrueTypeFont" =>
                document.Pages
                    .Select(page => page.GetResources(document))
                    .Where(resources => resources is not null)
                    .SelectMany(resources => resources!.GetFontNames()
                        .Select(name => resources.GetFont(name, document))
                        .Where(font => font is not null)
                        .Select(font => (IModelObject)new PdFontModelAdapter(font!, document)))
                    .ToList(),
            "PDXObject" or "PDXImage" or "PDXForm" =>
                document.Pages
                    .Select(page => page.GetResources(document))
                    .Where(resources => resources is not null)
                    .SelectMany(resources => new PdResourcesModelAdapter(resources!, document)
                        .GetLinkedObjects("XObjects"))
                    .Where(xobject =>
                        objectName == "PDXObject" ||
                        objectName == "PDXImage" && xobject is IPDXImage ||
                        objectName == "PDXForm" && xobject is IPDXForm)
                    .ToList(),
            "PDStructElem" or "SEDocument" or "SEDocumentFragment" or "SEPart" or "SEDiv"
                or "SESect" or "SEArt" or "SEBlockQuote" or "SEToc" or "SETOC" or "SETOCI"
                or "SETitle" or "SETitle" or "SEBibEntry" or "SENote" or "SEReference"
                or "SERuby" or "SERB" or "SERT" or "SERP" or "SEWarichu" or "SEWT"
                or "SEWP" or "SEFENote" or "SEForm" or "SEPrivate" or "SEStrong"
                or "SEEm" or "SESub" or "SEP" or "SEH" or "SEHn" or "SESpan" or "SETable" or "SETHead" or "SETBody"
                or "SETFoot" or "SETR" or "SETD" or "SETH" or "SEL" or "SELI" or "SELbl"
                or "SELBody" or "SETableCell"
                or "SETD" or "SETH" or "SETR" or "SECaption" or "SEFigure" or "SEFormula"
                or "SECode" or "SEQuote" or "SELink" or "SEAnnot" or "SEAside"
                or "SEIndex" or "SENonStruct" or "SENonStandard" or "SEMarkedContent" =>
                document.Catalog.Structure(document) is { } structure
                    ? CreateStructureContexts(objectName, structure, document)
                    : [],
            "PDStructTreeRoot" => document.Catalog.Structure(document) is { } structure
                ? [new PdStructTreeRootModelAdapter(structure, document.Reader)]
                : [],
            "MainXMPPackage" or "XMPPackage" =>
                GetCatalogMetadataPackageContexts(document, objectName),
            "PDFAIdentification" => GetIdentificationContexts(document, true),
            "PDFUAIdentification" => GetIdentificationContexts(document, false),
            _ => CreateGenericContexts(objectName, document)
        };
    }

    private static List<IModelObject> CreateGenericContexts(string objectName, PdfDocument document)
    {
        if (!PdGenericModelAdapter.IsKnownObjectType(objectName))
            return [];
        var result = new List<IModelObject>();
        var seen = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var pending = new Queue<CosValue>();
        pending.Enqueue(document.Reader.Trailer);
        foreach (var key in document.Reader.Keys)
        {
            var resolved = document.Reader.Resolve(key);
            if (resolved is not null)
                pending.Enqueue(resolved);
        }
        while (pending.Count > 0)
        {
            var value = pending.Dequeue();
            switch (value)
            {
                case CosIndirectObject indirect:
                    pending.Enqueue(indirect.Value);
                    break;
                case CosDictionary dictionary:
                    if (!seen.Add(dictionary))
                        break;
                    result.Add(new PdGenericModelAdapter(objectName, dictionary, document.Reader));
                    foreach (var entry in dictionary.Entries.Values)
                        if (entry is not null)
                            pending.Enqueue(entry);
                    break;
                case CosArray array:
                    foreach (var item in array.Values)
                        pending.Enqueue(item);
                    break;
                case CosStream stream:
                    if (seen.Add(stream.Dictionary))
                    {
                        result.Add(new PdGenericModelAdapter(objectName, stream.Dictionary, document.Reader));
                        foreach (var entry in stream.Dictionary.Entries.Values)
                            if (entry is not null)
                                pending.Enqueue(entry);
                    }
                    break;
            }
        }
        return result;
    }

    private static List<IModelObject> CreateCosContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        var seen = new HashSet<CosValue>();
        var pending = new Queue<CosValue>();

        pending.Enqueue(document.Reader.Trailer);
        foreach (var key in document.Reader.Keys)
        {
            var resolved = document.Reader.Resolve(key);
            if (resolved is not null)
                pending.Enqueue(resolved);
        }

        while (pending.Count > 0)
        {
            var value = pending.Dequeue();
            if (!seen.Add(value))
                continue;

            if (MatchesCosObject(objectName, value))
                result.Add(CosObjectModelAdapter.FromParserValue(value, document.Reader));

            switch (value)
            {
                case CosIndirectObject indirect:
                    pending.Enqueue(indirect.Value);
                    break;
                case CosArray array:
                    foreach (var item in array.Values)
                        pending.Enqueue(item);
                    break;
                case CosDictionary dictionary:
                    foreach (var item in dictionary.Entries.Values)
                        if (item is not null)
                            pending.Enqueue(item);
                    break;
                case CosStream stream:
                    foreach (var item in stream.Dictionary.Entries.Values)
                        if (item is not null)
                            pending.Enqueue(item);
                    break;
            }
        }

        return result;
    }

    private static bool MatchesCosObject(string objectName, CosValue value) =>
        objectName switch
        {
            "CosDict" => value is CosDictionary,
            "CosArray" => value is CosArray,
            "CosStream" => value is CosStream,
            "CosIndirect" => value is CosIndirectObject,
            "CosName" => value is CosName,
            "CosInteger" => value is CosInteger,
            "CosReal" => value is CosReal,
            "CosString" or "CosTextString" or "CosUnicodeName" or "CosLang" or "CosAlt"
                => value is CosString,
            "CosBool" => value is CosBoolean,
            "CosNull" => value is CosNull,
            _ => false
        };

    private static List<IModelObject> GetEncryptionContexts(PdfDocument document)
    {
        if (!document.Reader.Trailer.TryGetValue("Encrypt", out var encryptionValue))
            return [];
        var encryption = document.Reader.ResolveDictionary(encryptionValue);
        return encryption is null
            ? []
            : [new PdEncryptionModelAdapter(encryption, document.Reader)];
    }

    private static List<IModelObject> GetCatalogMetadataPackageContexts(
        PdfDocument document,
        string objectName)
    {
        if (!document.Catalog.Dictionary.TryGetValue("Metadata", out var metadataValue)
            || document.Reader.ResolveReference(metadataValue) is not VeraPdf.Parser.Cos.CosStream stream)
            return [];
        var package = CosXmpPackageModelAdapter.FromStream(
            stream,
            document.Reader,
            objectName == "MainXMPPackage",
            (true, null));
        return [package];
    }

    private static List<IModelObject> GetIdentificationContexts(PdfDocument document, bool isPdfA)
    {
        if (!document.Catalog.Dictionary.TryGetValue("Metadata", out var metadataValue)
            || document.Reader.ResolveReference(metadataValue) is not VeraPdf.Parser.Cos.CosStream stream)
            return [];
        var packets = VeraPdf.Library.Xmp.XmpPacket.Create();
        try
        {
            var bytes = new VeraPdf.Parser.Filters.PdfStreamFilterService().Decode(stream);
            packets = VeraPdf.Library.Xmp.XmpPacket.ParseDiscovered(new MemoryStream(bytes, false));
        }
        catch
        {
            return [];
        }
        IModelObject identification = isPdfA
            ? PdfaIdentificationModelAdapter.FromPacket(packets)
            : PdfuaIdentificationModelAdapter.FromPacket(packets);
        return [identification];
    }

    private static List<IModelObject> CreateStructureContexts(
        string objectName,
        VeraPdf.Parser.Pd.PdfStructure structure,
        PdfDocument document)
    {
        var root = new PdStructTreeRootModelAdapter(structure, document.Reader);
        var children = root.GetLinkedObjects("K");
        var result = new List<IModelObject>(children);
        foreach (var child in children)
        {
            if (child is IPDStructElem)
            {
                AddDescendants(child, result);
            }
        }
        if (objectName == "PDStructElem")
            return result;

        var structureType = objectName switch
        {
            "SEDocument" => "Document",
            "SEDocumentFragment" => "DocumentFragment",
            "SEPart" => "Part",
            "SEDiv" => "Div",
            "SESect" => "Sect",
            "SEArt" => "Art",
            "SEBlockQuote" => "BlockQuote",
            "SEP" => "P",
            "SEH" => "H",
            "SEHn" => "Hn",
            "SESpan" => "Span",
            "SEStrong" => "Strong",
            "SEEm" => "Em",
            "SESub" => "Sub",
            "SETitle" => "Title",
            "SETOC" or "SETOCI" => "TOC",
            "SEBibEntry" => "BibEntry",
            "SENote" => "Note",
            "SEReference" => "Reference",
            "SERuby" => "Ruby",
            "SERB" => "RB",
            "SERT" => "RT",
            "SERP" => "RP",
            "SEWarichu" => "Warichu",
            "SEWT" => "WT",
            "SEWP" => "WP",
            "SEFENote" => "FENote",
            "SEForm" => "Form",
            "SEPrivate" => "Private",
            "SESimpleContentItem" => null,
            "SEGraphicContentItem" => null,
            "SETextItem" => null,
            "SEMathMLStructElem" => null,
            "SETable" => "Table",
            "SETHead" => "THead",
            "SETBody" => "TBody",
            "SETFoot" => "TFoot",
            "SETR" => "TR",
            "SETD" => "TD",
            "SETH" => "TH",
            "SEL" => "L",
            "SELI" => "LI",
            "SELbl" => "Lbl",
            "SELBody" => "LBody",
            "SETableCell" or "SETD" or "SETH" => null,
            "SECaption" => "Caption",
            "SEFigure" => "Figure",
            "SEFormula" => "Formula",
            "SECode" => "Code",
            "SEQuote" => "Quote",
            "SELink" => "Link",
            "SEAnnot" => "Annot",
            "SEAside" => "Aside",
            "SEIndex" => "Index",
            "SENonStruct" => "NonStruct",
            "SENonStandard" => null,
            "SEMarkedContent" => null,
            _ => null
        };
        if (objectName == "SEMarkedContent")
            return result.Where(item => item is PdStructElemModelAdapter elem &&
                elem.GethasContentItems() == true).ToList();
        if (structureType is null)
            return objectName is "SETableCell" or "SETD" or "SETH"
                ? result.Where(item => item is IPDStructElem elem &&
                    elem.GetvalueS() is "TD" or "TH").ToList()
                : result;
        return result.Where(item => item is IPDStructElem elem &&
            elem.GetvalueS() == structureType).ToList();
    }

    private static void AddDescendants(IModelObject node, List<IModelObject> result)
    {
        foreach (var child in node.GetLinkedObjects("K"))
        {
            result.Add(child);
            if (child is IPDStructElem)
                AddDescendants(child, result);
        }
    }

    public static ValidationProfile ProfileFor(string flavour) =>
        BuiltInProfiles.ReadByFlavour(flavour);
}
