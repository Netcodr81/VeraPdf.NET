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
            variable => (object?) variable.Value ?? variable.DefaultValue,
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
            var contexts = CreateContexts(rule.Object, document, cosDocument, cosTrailer, pdDocument,
                profile.Flavour);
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
                        status = RuleExpressionEvaluator.Evaluate(
                            rule.Test ?? "false",
                            context,
                            ruleVariables,
                            configuration.MaxExpressionOperations)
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
                                    var evaluated = RuleExpressionEvaluator.Evaluate(
                                        argument.Expression,
                                        context,
                                        ruleVariables,
                                        configuration.MaxExpressionOperations);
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
                    context is null
                        ? null
                        : Location.FromValues(context.GetContext(), context.GetExtraContext()),
                    context is null ? rule.Object : context.GetObjectType(),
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
        IModelObject pdDocument,
        string? flavour)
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
            "PDMetadata" => pdDocument is PdDocumentModelAdapter metadataDocument
                ? metadataDocument.GetLinkedObjects("Metadata").ToList()
                : [],
            "PDOutputIntent" => pdDocument is PdDocumentModelAdapter outputIntentDocument
                ? outputIntentDocument.GetLinkedObjects("outputIntents")
                    .SelectMany(outputIntents => outputIntents.GetLinkedObjects("outputIntents"))
                    .ToList()
                : [],
            "ICCProfile" => CreateIccInputContexts(document)
                .Concat(pdDocument is PdDocumentModelAdapter profileDocument
                    ? profileDocument.GetLinkedObjects("outputIntents")
                        .SelectMany(outputIntents => outputIntents.GetLinkedObjects("outputIntents"))
                        .SelectMany(outputIntent => outputIntent.GetLinkedObjects("destProfile"))
                    : [])
                .ToList(),
            "OutputIntents" => pdDocument is PdDocumentModelAdapter documentAdapter
                ? documentAdapter.GetLinkedObjects("outputIntents").ToList()
                : [],
            "ICCOutputProfile" => pdDocument is PdDocumentModelAdapter outputProfileDocument
                ? outputProfileDocument.GetLinkedObjects("outputIntents")
                    .SelectMany(outputIntents => outputIntents.GetLinkedObjects("outputIntents"))
                    .SelectMany(outputIntent => outputIntent.GetLinkedObjects("destProfile"))
                    .ToList()
                : [],
            "ICCInputProfile" => CreateIccInputContexts(document),
            "JPEG2000" => CreateJpeg2000Contexts(document),
            "CMapFile" => CreateCMapFileContexts(document),
            "Glyph" => CreateGlyphContexts(document),
            "PDAction" or "PDGoToAction" or "PDNamedAction" or "PDAdditionalActions" =>
                CreateActionContexts(objectName, document),
            "PDAcroForm" or "PDFormField" or "PDTextField" or "PDSignatureField" =>
                CreateFormContexts(objectName, document),
            "PDExtGState" or "PDHalftone" or "PDGroup" =>
                CreateResourceContexts(objectName, document),
            "PDOCConfig" or "PDPerms" or "PDSignature" or "PDSigRef" or "PDOutline" =>
                CreateCatalogObjectContexts(objectName, document),
            "PD3DStream" or "PDMediaClip" =>
                CreateAnnotationMediaContexts(objectName, document),
            "PDEncryption" => GetEncryptionContexts(document),
            "PDPage" => document.Pages
                .Select((page, index) => (IModelObject) new PdPageModelAdapter(page, document, index))
                .ToList(),
            "PDColorSpace" or "PDCalGray" or "PDCalRGB" or "PDDeviceCMYK" or
                "PDDeviceGray" or "PDDeviceRGB" or "PDDeviceN" or "PDICCBased" or
                "PDICCBasedCMYK" or "PDIndexed" or "PDLab" or "PDPattern" or "PDSeparation" =>
                CreateColorSpaceContexts(objectName, document),
            "PDAnnot" or "PDMarkupAnnot" or "PDFileAttachmentAnnot" or "PDInkAnnot"
                or "PDRubberStampAnnot" or "PDWidgetAnnot" or "PDLinkAnnot" or "PD3DAnnot"
                or "PDMovieAnnot" or "PDPopupAnnot" or "PDPrinterMarkAnnot" or "PDRichMediaAnnot"
                or "PDScreenAnnot" or "PDSoundAnnot" or "PDTrapNetAnnot" or "PDWatermarkAnnot" =>
                document.Pages
                    .SelectMany(page => page.GetAnnotations(document))
                    .Select(annotation => PdAnnotModelAdapter.CreateForParserValue(annotation, document))
                    .Where(annotation =>
                        objectName == "PDAnnot" ||
                        annotation.GetObjectType() == objectName ||
                        annotation.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
                    .ToList(),
            "PDDestination" => document.Pages
                .SelectMany(page => page.GetAnnotations(document))
                .Where(annotation => annotation.GetName("Subtype") == "Link")
                .Select(annotation => (PdLinkAnnotModelAdapter)
                    PdAnnotModelAdapter.CreateForParserValue(annotation, document))
                .SelectMany(link => link.GetLinkedObjects("Dest"))
                .ToList(),
            "PDContentStream" => CreateContentStreamContexts(document)
                .Cast<IModelObject>()
                .ToList(),
            "PDInlineImage" => CreateContentStreamContexts(document)
                .SelectMany(stream => stream.GetLinkedObjects("inlineImages"))
                .ToList(),
            "PDResources" => document.Pages
                .Select(page => page.GetResources(document))
                .Where(resources => resources is not null)
                .Select(resources => (IModelObject) new PdResourcesModelAdapter(resources!, document))
                .ToList(),
            "PDFont" or "PDSimpleFont" or "PDType1Font" or "PDTrueTypeFont" or
                "PDType3Font" or "PDType0Font" or "PDCIDFont" =>
                document.Pages
                    .Select(page => page.GetResources(document))
                    .Where(resources => resources is not null)
                    .SelectMany(resources => resources!.GetFontNames()
                        .Select(name => resources.GetFont(name, document))
                        .Where(font => font is not null)
                        .Select(font => PdFontModelAdapter.FromParserValue(font!, document))
                        .Where(font =>
                            font.GetObjectType() == objectName ||
                            font.GetSuperTypes().Contains(objectName, StringComparer.Ordinal)))
                    .ToList(),
            "PDCMap" or "PDReferencedCMap" =>
                CreateCMapContexts(objectName, document),
            "PDMaskImage" or "PDSMaskImage" =>
                CreateMaskImageContexts(objectName, document),
            "Op_q_gsave" or "Op_Undefined" =>
                CreateOperatorContexts(objectName, document),
            "PDXForm" => CreateFormXObjectContexts(document),
            "SEGraphicContentItem" => PdfSignatureAppearanceGraphicContexts.CreateContexts(document).ToList(),
            "PDXObject" or "PDXImage" =>
                document.Pages
                    .Select(page => page.GetResources(document))
                    .Where(resources => resources is not null)
                    .SelectMany(resources => new PdResourcesModelAdapter(resources!, document)
                        .GetLinkedObjects("XObjects"))
                    .Where(xobject =>
                        objectName == "PDXObject" ||
                        objectName == "PDXImage" && xobject is IPDXImage)
                    .ToList(),
            "PDStructElem" or "SEArtifact" or "SEDocument" or "SEDocumentFragment" or "SEPart" or "SEDiv"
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
                    ? CreateStructureContexts(objectName, structure, document, flavour)
                    : [],
            "PDStructTreeRoot" => document.Catalog.Structure(document) is { } structure
                ? [new PdStructTreeRootModelAdapter(structure, document.Reader, flavour: flavour)]
                : [],
            "MainXMPPackage" or "XMPPackage" =>
                GetCatalogMetadataPackageContexts(document, objectName),
            "PDFAIdentification" => GetIdentificationContexts(document, true),
            "PDFUAIdentification" => GetIdentificationContexts(document, false),
            _ => CreateGenericContexts(objectName, document)
        };
    }

    private static List<IModelObject> CreateFormContexts(string objectName, PdfDocument document)
    {
        if (!document.Catalog.Dictionary.TryGetValue("AcroForm", out var formValue) ||
            document.Reader.ResolveDictionary(formValue) is not { } form)
            return [];
        var acroForm = new PdAcroFormModelAdapter(form, document.Reader);
        if (objectName == "PDAcroForm")
            return [acroForm];

        var fields = acroForm.GetLinkedObjects("formFields");
        var result = new List<IModelObject>();
        var pending = new Queue<IModelObject>(fields);
        while (pending.Count > 0)
        {
            var field = pending.Dequeue();
            result.Add(field);
            foreach (var kid in field.GetLinkedObjects("Kids"))
                pending.Enqueue(kid);
        }

        return result
            .Where(field =>
                field.GetObjectType() == objectName ||
                field.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
            .ToList();
    }

    private static List<IModelObject> CreateResourceContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null)
                continue;
            if (objectName == "PDGroup")
            {
                if (page.Dictionary.TryGetValue("Group", out var groupValue) &&
                    document.Reader.ResolveDictionary(groupValue) is { } group)
                    result.Add(new PdGroupModelAdapter(group, document.Reader));
                continue;
            }

            if (objectName == "PDExtGState")
            {
                if (!resources.Dictionary.TryGetValue("ExtGState", out var value))
                    continue;
                var dictionary = document.Reader.ResolveDictionary(value);
                if (dictionary is null)
                    continue;
                foreach (var entry in dictionary.Entries.Values)
                    if (document.Reader.ResolveDictionary(entry) is { } state)
                        result.Add(new PdExtGStateModelAdapter(state, document.Reader));
            }
            else if (objectName == "PDHalftone")
            {
                if (!resources.Dictionary.TryGetValue("ExtGState", out var extStateValue) ||
                    document.Reader.ResolveDictionary(extStateValue) is not { } extStates)
                    continue;
                foreach (var entry in extStates.Entries.Values)
                    if (document.Reader.ResolveDictionary(entry) is { } state &&
                        state.TryGetValue("HT", out var htValue))
                        result.Add(new PdHalftoneModelAdapter(
                            document.Reader.ResolveReference(htValue) ?? htValue,
                            document.Reader));
            }
        }

        return result;
    }

    private static List<IModelObject> CreateCatalogObjectContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        if (objectName == "PDOCConfig")
        {
            if (document.Catalog.Dictionary.TryGetValue("OCProperties", out var ocValue) &&
                document.Reader.ResolveDictionary(ocValue) is { } oc)
            {
                if (oc.TryGetValue("D", out var defaultValue) &&
                    document.Reader.ResolveDictionary(defaultValue) is { } defaultConfig)
                    result.Add(new PdOcConfigModelAdapter(defaultConfig, document.Reader));
                if (oc.TryGetValue("Configs", out var configsValue) &&
                    document.Reader.ResolveReference(configsValue) is CosArray configs)
                    foreach (var item in configs.Values)
                        if (document.Reader.ResolveDictionary(item) is { } config)
                            result.Add(new PdOcConfigModelAdapter(config, document.Reader));
            }
        }
        else if (objectName == "PDPerms")
        {
            if (document.Catalog.Dictionary.TryGetValue("Perms", out var permsValue) &&
                document.Reader.ResolveDictionary(permsValue) is { } perms)
                result.Add(new PdPermsModelAdapter(perms));
        }
        else if (objectName is "PDSignature" or "PDSigRef")
        {
            foreach (var field in GetFormFields(document))
            {
                var ft = field.TryGetValue("FT", out var ftValue)
                    ? document.Reader.ResolveReference(ftValue) as CosName
                    : null;
                if (ft?.Text != "Sig" || !field.TryGetValue("V", out var signatureValue) ||
                    document.Reader.ResolveDictionary(signatureValue) is not { } signature)
                    continue;
                if (objectName == "PDSignature")
                    result.Add(new PdSignatureModelAdapter(signature, document.Reader));
                else if (signature.TryGetValue("Reference", out var refsValue) &&
                         document.Reader.ResolveReference(refsValue) is CosArray refs)
                    foreach (var item in refs.Values)
                        if (document.Reader.ResolveDictionary(item) is { } reference)
                            result.Add(new PdSigRefModelAdapter(reference, document.Reader));
            }
        }
        else if (objectName == "PDOutline")
        {
            if (document.Catalog.Dictionary.TryGetValue("Outlines", out var outlinesValue) &&
                document.Reader.ResolveDictionary(outlinesValue) is not null)
                result.Add(new PdGenericModelAdapter("PDOutline", document.Reader.ResolveDictionary(outlinesValue)!, document.Reader));
        }

        return result;
    }

    private static IReadOnlyList<CosDictionary> GetFormFields(PdfDocument document)
    {
        if (!document.Catalog.Dictionary.TryGetValue("AcroForm", out var formValue) ||
            document.Reader.ResolveDictionary(formValue) is not { } form ||
            !form.TryGetValue("Fields", out var fieldsValue) ||
            document.Reader.ResolveReference(fieldsValue) is not CosArray fields)
            return [];
        var result = new List<CosDictionary>();
        foreach (var item in fields.Values)
            if (document.Reader.ResolveDictionary(item) is { } field)
                result.Add(field);
        return result;
    }

    private static List<IModelObject> CreateCMapContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null)
                continue;
            foreach (var fontName in resources.GetFontNames())
            {
                var font = resources.GetFont(fontName, document);
                if (font is null)
                    continue;
                var fontAdapter = PdFontModelAdapter.FromParserValue(font, document);
                foreach (var cmap in fontAdapter.GetLinkedObjects("Encoding"))
                {
                    if (objectName == "PDCMap" ||
                        cmap.GetObjectType() == objectName ||
                        cmap.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
                        result.Add(cmap);
                }
            }
        }

        return result;
    }

    private static List<IModelObject> CreateFormXObjectContexts(PdfDocument document)
    {
        var result = new List<IModelObject>();
        var pendingResources = new Queue<CosDictionary>();
        var pendingForms = new Queue<(CosStream Stream, CosDictionary? InheritedResources)>();
        foreach (var page in document.Pages)
            if (page.GetResources(document) is { } resources)
                pendingResources.Enqueue(resources.Dictionary);

        foreach (var page in document.Pages)
        foreach (var annotation in page.GetAnnotations(document))
        foreach (var appearance in PdAnnotModelAdapter
                     .CreateForParserValue(annotation, document)
                     .GetLinkedObjects("appearance")
                     .OfType<PdXFormModelAdapter>())
            if (appearance.Stream is { } stream)
                pendingForms.Enqueue((stream, appearance.InheritedResources));
            else if (appearance.IsUnresolvedAppearance)
                result.Add(appearance);

        var visitedResources = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var visitedForms = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        while (pendingResources.Count > 0 || pendingForms.Count > 0)
        {
            while (pendingForms.TryDequeue(out var pendingForm))
            {
                var form = pendingForm.Stream.Dictionary;
                if (!form.TryGetValue("Subtype", out var subtypeValue) ||
                    document.Reader.ResolveReference(subtypeValue) is not CosName {Text: "Form"} ||
                    !visitedForms.Add(form))
                    continue;

                result.Add(new PdXFormModelAdapter(
                    form,
                    pendingForm.Stream,
                    document,
                    pendingForm.InheritedResources));
                var formResources = form.TryGetValue("Resources", out var formResourcesValue)
                    ? document.Reader.ResolveDictionary(formResourcesValue)
                    : pendingForm.InheritedResources;
                if (formResources is not null)
                    pendingResources.Enqueue(formResources);
            }

            if (!pendingResources.TryDequeue(out var resources) || !visitedResources.Add(resources))
                continue;
            if (!resources.TryGetValue("XObject", out var xObjectResourcesValue) ||
                document.Reader.ResolveDictionary(xObjectResourcesValue) is not { } xObjectResources)
                continue;

            foreach (var xObjectValue in xObjectResources.Entries.Values)
                if (document.Reader.ResolveReference(xObjectValue) is CosStream stream)
                    pendingForms.Enqueue((stream, resources));
        }

        return result;
    }

    private static List<PdContentStreamModelAdapter> CreateContentStreamContexts(PdfDocument document)
    {
        var result = new List<PdContentStreamModelAdapter>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document)?.Dictionary;
            var namedPropertyResources = resources is not null &&
                                         resources.TryGetValue("Properties", out var propertiesValue)
                ? document.Reader.ResolveDictionary(propertiesValue)
                : null;
            result.AddRange(page.GetContents(document).Select(stream =>
                new PdContentStreamModelAdapter(
                    stream,
                    namedPropertyResources,
                    document.Reader,
                    document,
                    resources)));
        }

        foreach (var form in CreateFormXObjectContexts(document).OfType<PdXFormModelAdapter>())
            result.AddRange(form.GetLinkedObjects("contentStream").OfType<PdContentStreamModelAdapter>());
        return result;
    }

    private static List<IModelObject> CreateMaskImageContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null)
                continue;
            foreach (var xobject in new PdResourcesModelAdapter(resources, document).GetLinkedObjects("XObjects"))
            {
                foreach (var linkName in new[] {"Mask", "SMask"})
                foreach (var mask in xobject.GetLinkedObjects(linkName))
                    if (mask.GetObjectType() == objectName ||
                        mask.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
                        result.Add(mask);
            }
        }

        return result;
    }

    private static List<IModelObject> CreateOperatorContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var content in CreateContentStreamContexts(document))
        {
            foreach (var operatorObject in content.GetLinkedObjects("operators"))
            {
                var name = operatorObject.GetObjectType();
                if (objectName == "Op_q_gsave" && name == "Op_q_gsave")
                    result.Add(operatorObject);
                if (objectName == "Op_Undefined")
                    result.Add(operatorObject);
            }
        }

        return result;
    }

    private static List<IModelObject> CreateIccInputContexts(PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null ||
                !resources.Dictionary.TryGetValue("ColorSpace", out var value) ||
                document.Reader.ResolveDictionary(value) is not { } colorSpaces)
                continue;
            foreach (var colorSpaceValue in colorSpaces.Entries.Values)
            {
                var colorSpace = PdColorSpaceModelAdapter.CreateForParserValue(
                    colorSpaceValue, document.Reader, resources);
                if (colorSpace is not null)
                    result.AddRange(colorSpace.GetLinkedObjects("iccProfile"));
            }
        }

        return result;
    }

    private static List<IModelObject> CreateJpeg2000Contexts(PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null)
                continue;
            var resourceAdapter = new PdResourcesModelAdapter(resources, document);
            foreach (var xobject in resourceAdapter.GetLinkedObjects("XObjects"))
                result.AddRange(xobject.GetLinkedObjects("jpxStream"));
        }

        return result;
    }

    private static List<IModelObject> CreateCMapFileContexts(PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document);
            if (resources is null)
                continue;
            foreach (var fontName in resources.GetFontNames())
            {
                var font = resources.GetFont(fontName, document);
                if (font is null)
                    continue;
                var fontAdapter = PdFontModelAdapter.FromParserValue(font, document);
                foreach (var cmap in fontAdapter.GetLinkedObjects("Encoding"))
                    result.AddRange(cmap.GetLinkedObjects("embeddedFile"));
            }
        }

        return result;
    }

    private static List<IModelObject> CreateGlyphContexts(PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var content in CreateContentStreamContexts(document))
        foreach (var operatorObject in content.GetLinkedObjects("operators"))
            result.AddRange(operatorObject.GetLinkedObjects("usedGlyphs"));

        return result;
    }

    private static List<IModelObject> CreateAnnotationMediaContexts(string objectName, PdfDocument document)
    {
        var result = new List<IModelObject>();
        foreach (var page in document.Pages)
        {
            foreach (var annotation in page.GetAnnotations(document))
            {
                if (objectName == "PD3DStream" &&
                    annotation.GetName("Subtype") == "3D" &&
                    annotation.Dictionary.TryGetValue("3DD", out var streamValue) &&
                    document.Reader.ResolveDictionary(streamValue) is { } stream)
                    result.Add(new Pd3DStreamModelAdapter(stream, document.Reader));
                if (objectName == "PDMediaClip")
                {
                    if (annotation.Dictionary.TryGetValue("A", out var actionValue) &&
                        document.Reader.ResolveDictionary(actionValue) is { } action &&
                        action.TryGetValue("C", out var clipValue) &&
                        document.Reader.ResolveDictionary(clipValue) is { } clip)
                        result.Add(new PdMediaClipModelAdapter(clip, document.Reader));
                }
            }
        }

        return result;
    }

    private static List<IModelObject> CreateActionContexts(string objectName, PdfDocument document)
    {
        var additionalActions = new List<IModelObject>();
        var pendingActions = new Queue<IModelObject>();

        foreach (var page in document.Pages)
        {
            var pageAdapter = new PdPageModelAdapter(page, document, 0);
            AddAdditionalActions(pageAdapter, additionalActions, pendingActions);
            foreach (var annotation in page.GetAnnotations(document))
            {
                var annotationAdapter = PdAnnotModelAdapter.CreateForParserValue(annotation, document);
                foreach (var action in annotationAdapter.GetLinkedObjects("A"))
                    pendingActions.Enqueue(action);
                AddAdditionalActions(annotationAdapter, additionalActions, pendingActions);
            }
        }

        if (document.Catalog.Dictionary.TryGetValue("OpenAction", out var openActionValue) &&
            document.Reader.ResolveDictionary(openActionValue) is { } openAction &&
            openAction.TryGetValue("S", out var actionType) &&
            document.Reader.ResolveReference(actionType) is CosName)
        {
            pendingActions.Enqueue(PdActionModelAdapter.FromParserValue(openAction, document.Reader));
        }

        var actions = new List<IModelObject>();
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        while (pendingActions.Count > 0)
        {
            var action = pendingActions.Dequeue();
            if (action is not PdActionModelAdapter adapter || !visited.Add(adapter.Dictionary))
                continue;
            actions.Add(adapter);
            foreach (var next in adapter.GetLinkedObjects("Next"))
                pendingActions.Enqueue(next);
        }

        var contexts = objectName == "PDAdditionalActions"
            ? additionalActions
            : actions;
        return contexts
            .Where(context =>
                context.GetObjectType() == objectName ||
                context.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
            .ToList();
    }

    private static void AddAdditionalActions(
        IModelObject parent,
        ICollection<IModelObject> additionalActions,
        Queue<IModelObject> pendingActions)
    {
        foreach (var actions in parent.GetLinkedObjects("AA"))
        {
            additionalActions.Add(actions);
            foreach (var action in actions.GetLinkedObjects("Actions"))
                pendingActions.Enqueue(action);
        }
    }

    private static List<IModelObject> CreateColorSpaceContexts(string objectName, PdfDocument document)
    {
        return document.Pages
            .Select(page => page.GetResources(document))
            .Where(resources => resources is not null)
            .SelectMany(resources =>
            {
                if (!resources!.Dictionary.TryGetValue("ColorSpace", out var value) ||
                    document.Reader.ResolveDictionary(value) is not { } colorSpaces)
                    return Enumerable.Empty<IModelObject>();
                return colorSpaces.Entries.Values
                    .Select(value => PdColorSpaceModelAdapter.CreateForParserValue(
                        value,
                        document.Reader,
                        resources))
                    .OfType<IModelObject>();
            })
            .Where(colorSpace =>
                objectName == "PDColorSpace" ||
                colorSpace.GetObjectType() == objectName ||
                colorSpace.GetSuperTypes().Contains(objectName, StringComparer.Ordinal))
            .ToList();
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
        PdfDocument document,
        string? flavour)
    {
        var catalogLanguage = document.Catalog.Dictionary.TryGetValue("Lang", out var languageValue) &&
                              document.Reader.ResolveReference(languageValue) is CosString language
            ? language.Text
            : null;
        var root = new PdStructTreeRootModelAdapter(structure, document.Reader, catalogLanguage, flavour);
        var children = root.GetLinkedObjects("K");
        var result = new List<IModelObject>();
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        foreach (var child in children)
        {
            if (child is IPDStructElem && child is PdStructElemModelAdapter)
            {
                AddDescendants(child, result, visited);
            }
        }

        if (objectName == "PDStructElem")
            return result;

        var structureType = objectName switch
        {
            "SEArtifact" => "Artifact",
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
        if (structureType == "Hn")
            return result.Where(item => item is IPDStructElem elem &&
                                        elem.GetstandardType() is "H1" or "H2" or "H3" or "H4" or "H5" or "H6")
                .ToList();
        if (structureType is null)
            return objectName is "SETableCell" or "SETD" or "SETH"
                ? result.Where(item => item is IPDStructElem elem &&
                                       elem.GetstandardType() is "TD" or "TH").ToList()
                : result;
        return result.Where(item => item is IPDStructElem elem &&
                                    elem.GetstandardType() == structureType).ToList();
    }

    private static void AddDescendants(IModelObject node, List<IModelObject> result,
        HashSet<CosDictionary> visited)
    {
        var pending = new Stack<IModelObject>();
        pending.Push(node);
        while (pending.TryPop(out var current))
        {
            if (current is not PdStructElemModelAdapter element || !visited.Add(element.Element))
                continue;

            result.Add(current);
            var children = current.GetLinkedObjects("K");
            for (var index = children.Count - 1; index >= 0; index--)
                if (children[index] is IPDStructElem)
                    pending.Push(children[index]);
        }
    }

    public static ValidationProfile ProfileFor(string flavour) =>
        BuiltInProfiles.ReadByFlavour(flavour);
}