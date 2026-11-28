using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.PDLayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Fonts;
using VeraPdf.Parser.Pd;
using VeraPdf.Model.Operator;
using VeraPdf.Library.Validation.Gf.Model.Cos;

namespace VeraPdf.Library.Validation.Gf.Model.Pd;

public sealed class PdOutputIntentModelAdapter : GenericModelObject, IPDOutputIntent
{
    private readonly CosDictionary _intent;
    private readonly PdfDocumentReader _reader;

    public PdOutputIntentModelAdapter(CosDictionary intent, PdfDocumentReader reader)
        : base("PDOutputIntent")
    {
        _intent = intent;
        _reader = reader;
    }

    public string? GetdestOutputProfileIndirect()
    {
        if (!_intent.TryGetValue("DestOutputProfile", out var value))
            return null;
        return value is CosIndirectReference reference
            ? $"{reference.ObjectNumber} {reference.Generation}"
            : null;
    }
    public bool? GetcontainsDestOutputProfileRef() =>
        _intent.TryGetValue("DestOutputProfile", out _);
    public string? GetOutputConditionIdentifier()
    {
        if (!_intent.TryGetValue("OutputConditionIdentifier", out var value))
            return null;
        return value is CosString text ? text.Text : null;
    }
    public string? GetS()
    {
        if (!_intent.TryGetValue("S", out var value))
            return null;
        return value is CosName name ? name.Text : null;
    }
    public string? GetICCProfileMD5()
    {
        if (!_intent.TryGetValue("DestOutputProfile", out var value))
            return null;
        var resolved = _reader.ResolveReference(value);
        if (resolved is not CosStream stream)
            return null;
        return Convert.ToHexString(System.Security.Cryptography.MD5.HashData(stream.RawData)).ToLowerInvariant();
    }
    public string? Getentries() => string.Join("&", _intent.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class OutputIntentsModelAdapter : GenericModelObject, IOutputIntents
{
    private readonly IReadOnlyList<CosDictionary> _intents;
    private readonly PdfDocumentReader _reader;

    public OutputIntentsModelAdapter(IReadOnlyList<CosDictionary> intents, PdfDocumentReader reader)
        : base("OutputIntents")
    {
        _intents = intents;
        _reader = reader;
    }

    public bool? GetsameOutputProfileIndirect()
    {
        if (_intents.Count < 2)
            return null;
        var profiles = _intents
            .Where(intent => intent.TryGetValue("DestOutputProfile", out _))
            .Select(intent =>
            {
                intent.TryGetValue("DestOutputProfile", out var value);
                return value is CosIndirectReference reference
                    ? reference
                    : null;
            })
            .Where(reference => reference is not null)
            .ToArray();
        if (profiles.Length == 0)
            return null;
        return profiles.All(reference =>
            reference!.ObjectNumber == profiles[0]!.ObjectNumber &&
            reference.Generation == profiles[0]!.Generation);
    }
    public string? GetoutputProfileIndirects()
    {
        var values = _intents
            .Select(intent =>
            {
                if (!intent.TryGetValue("DestOutputProfile", out var value))
                    return null;
                return value is CosIndirectReference reference
                    ? $"{reference.ObjectNumber} {reference.Generation}"
                    : null;
            })
            .Where(value => value is not null)
            .ToArray();
        return values.Length == 0 ? null : string.Join("&", values);
    }
    public long? GetnumberOfPDFAOutputIntents()
    {
        return _intents.Count(intent =>
            intent.TryGetValue("S", out var value) &&
            value is CosName name &&
            name.Text is "GTS_PDFA1" or "PDFA");
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "outputIntents"
            ? _intents.Select(intent => (IModelObject)new PdOutputIntentModelAdapter(intent, _reader)).ToArray()
            : base.GetLinkedObjects(linkName);
}

public sealed class PdDocumentModelAdapter : GenericModelObject, IPDDocument
{
    private readonly PdfDocument _document;

    private PdDocumentModelAdapter(PdfDocument document) : base("PDDocument")
    {
        _document = document;
    }

    public static IPDDocument FromParserValue(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new PdDocumentModelAdapter(document);
    }

    public bool? GetcontainsMetadata() => _document.Catalog.Metadata(_document) is not null;
    public bool? GetcontainsStructTreeRoot() => _document.Catalog.Structure(_document) is not null;
    public bool? GetcontainsLang() =>
        _document.Catalog.Dictionary.TryGetValue("Lang", out var value) &&
        value is not null;
    public bool? GetcontainsAA() =>
        _document.Catalog.Dictionary.TryGetValue("AA", out var value) &&
        value is not null;
    public bool? GetcontainsAlternatePresentations()
    {
        if (!_document.Catalog.Dictionary.TryGetValue("Names", out var namesValue))
            return false;
        var names = _document.Reader.ResolveDictionary(namesValue);
        return names?.TryGetValue("AlternatePresentations", out _) == true;
    }
    public string? GetoutputColorSpace() => null;
    public string? GetVersion() => _document.Catalog.GetName("Version");
    public string? GetpdfVersion() =>
        _document.Reader.PdfVersion.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    public string? Getheader() => $"%PDF-{GetpdfVersion()}";
    public string? GetmostCommonOrientation()
    {
        var orientations = _document.Pages
            .Select(page => GetPageOrientation(page, _document))
            .Where(value => value is not null)
            .GroupBy(value => value!, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .ToArray();
        return orientations.Length == 0 ? null : orientations[0].Key;
    }
    public bool? GetcontainsXRefStream()
    {
        foreach (var key in _document.Reader.Keys)
        {
            var resolved = _document.Reader.Resolve(key);
            if (resolved is CosIndirectObject indirect &&
                indirect.Value is CosStream stream &&
                stream.Dictionary.TryGetValue("Type", out var type) &&
                type is CosName { Text: "XRef" })
                return true;
        }
        return false;
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Pages" or "pages" => _document.Pages.Select((page, index) =>
                (IModelObject)new PdPageModelAdapter(page, _document, index)).ToArray(),
            "Catalog" => [new PdCatalogModelAdapter(_document.Catalog, _document)],
            "Metadata" => _document.Catalog.Metadata(_document) is { } metadata
                ? [new PdMetadataModelAdapter(metadata, _document.Reader, true)]
                : Array.Empty<IModelObject>(),
            "StructTreeRoot" => _document.Catalog.Structure(_document) is { } structure
                ? [new PdStructTreeRootModelAdapter(structure, _document.Reader)]
                : Array.Empty<IModelObject>(),
            "outputIntents" => GetOutputIntents(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetOutputIntents()
    {
        if (!_document.Catalog.Dictionary.TryGetValue("OutputIntents", out var value))
            return Array.Empty<IModelObject>();
        var resolved = _document.Reader.ResolveReference(value);
        if (resolved is not CosArray array)
            return Array.Empty<IModelObject>();
        var intents = new List<CosDictionary>();
        foreach (var item in array.Values)
        {
            var intent = _document.Reader.ResolveDictionary(item);
            if (intent is not null)
                intents.Add(intent);
        }
        return intents.Count == 0
            ? Array.Empty<IModelObject>()
            : [new OutputIntentsModelAdapter(intents.AsReadOnly(), _document.Reader)];
    }

    internal static string? GetPageOrientation(PdfPage page, PdfDocument document)
    {
        var box = page.GetMediaBox(document);
        if (box is null || box.Length < 4)
            return null;
        var width = box[2] - box[0];
        var height = box[3] - box[1];
        if (Math.Abs(width - height) < 0.0001)
            return "Square";
        return width > height ? "Landscape" : "Portrait";
    }

    public string? Getentries() => string.Join("&", _document.Catalog.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdEncryptionModelAdapter : GenericModelObject, IPDEncryption
{
    private readonly CosDictionary _encryption;
    private readonly PdfDocumentReader _reader;

    public PdEncryptionModelAdapter(CosDictionary encryption, PdfDocumentReader reader)
        : base("PDEncryption")
    {
        _encryption = encryption;
        _reader = reader;
    }

    public long? GetP()
    {
        if (!_encryption.TryGetValue("P", out var value))
            return null;
        var resolved = _reader.ResolveReference(value);
        return resolved is CosInteger integer ? integer.Value : null;
    }

    public string? Getentries() => string.Join("&", _encryption.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdPageModelAdapter : GenericModelObject, IPDPage
{
    private readonly PdfPage _page;
    private readonly PdfDocument _document;
    private readonly int _pageNumber;

    internal PdPageModelAdapter(PdfPage page, PdfDocument document, int pageNumber) : base("PDPage")
    {
        _page = page;
        _document = document;
        _pageNumber = pageNumber;
    }

    public static IPDPage FromParserValue(PdfPage page, PdfDocument document, int pageNumber)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(document);
        return new PdPageModelAdapter(page, document, pageNumber);
    }

    public bool? GetcontainsAnnotations() => _page.GetAnnotations(_document).Count > 0;
    public bool? GetcontainsPresSteps() => _page.Dictionary.TryGetValue("PresSteps", out _);
    public bool? GetcontainsTransparency() =>
        _page.Dictionary.TryGetValue("Group", out var group) &&
        _document.Reader.ResolveDictionary(group)?.TryGetValue("S", out _) == true;
    public bool? GetcontainsGroupCS() =>
        _page.Dictionary.TryGetValue("Group", out var group) &&
        _document.Reader.ResolveDictionary(group)?.TryGetValue("CS", out _) == true;
    public bool? GetcontainsAA() => _page.Dictionary.TryGetValue("AA", out _);
    public string? GetTabs() => _page.GetName("Tabs");
    public string? Getorientation() => PdDocumentModelAdapter.GetPageOrientation(_page, _document);
    public string? GetoutputColorSpace() => null;
    public long? GetpageNumber() => _pageNumber;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Annotations" or "Annots" => _page.GetAnnotations(_document)
                .Select(annotation => (IModelObject)new PdAnnotModelAdapter(annotation, _document))
                .ToArray(),
            "Resources" => _page.GetResources(_document) is { } resources
                ? [new PdResourcesModelAdapter(resources, _document)]
                : Array.Empty<IModelObject>(),
            "ContentStreams" or "Contents" => _page.GetContents(_document)
                .Select(stream => (IModelObject)new PdContentStreamModelAdapter(stream))
                .ToArray(),
            _ => base.GetLinkedObjects(linkName)
        };

    public string? Getentries() => string.Join("&", _page.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

internal sealed class PdCatalogModelAdapter : GenericModelObject, IPDObject
{
    public PdCatalogModelAdapter(PdfCatalog catalog, PdfDocument document) : base("PDDocument")
    {
        Catalog = catalog;
    }
    public PdfCatalog Catalog { get; }
    public string? Getentries() => string.Join("&", Catalog.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdResourcesModelAdapter : GenericModelObject, IPDResources
{
    private readonly PdfResources _resources;
    private readonly PdfDocument _document;

    public PdResourcesModelAdapter(PdfResources resources, PdfDocument document) : base("PDResources")
    {
        _resources = resources;
        _document = document;
    }

    public static IPDResources FromParserValue(PdfResources resources, PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(document);
        return new PdResourcesModelAdapter(resources, document);
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "resourcesNames" or "ResourceNames" => _resources.GetFontNames()
                .Concat(_resources.GetXObjectNames())
                .Concat(_resources.GetColorSpaceNames())
                .Distinct(StringComparer.Ordinal)
                .Select(name => CosNameModelAdapter.FromInternalRepresentation(name))
                .ToArray(),
            "Fonts" or "fonts" => _resources.GetFontNames()
                .Select(name => _resources.GetFont(name, _document))
                .Where(font => font is not null)
                .Select(font => (IModelObject)new PdFontModelAdapter(font!, _document))
                .ToArray(),
            "XObjects" or "xobjects" => GetXObjects(),
            _ => base.GetLinkedObjects(linkName)
        };

    internal IReadOnlyList<CosDictionary> GetXObjectDictionaries()
    {
        if (!_resources.Dictionary.TryGetValue("XObject", out var xobjectValue))
            return Array.Empty<CosDictionary>();
        var resolved = _document.Reader.ResolveReference(xobjectValue);
        if (resolved is not CosDictionary dictionaries)
            return Array.Empty<CosDictionary>();
        var result = new List<CosDictionary>();
        foreach (var value in dictionaries.Entries.Values)
        {
            var resolvedXObject = _document.Reader.ResolveReference(value);
            if (resolvedXObject is CosStream stream)
                result.Add(stream.Dictionary);
            else if (resolvedXObject is CosDictionary dictionary)
                result.Add(dictionary);
        }
        return result.AsReadOnly();
    }

    private IReadOnlyList<IModelObject> GetXObjects()
    {
        var result = new List<IModelObject>();
        foreach (var xobject in GetXObjectDictionaries())
        {
            var subtype = xobject.TryGetValue("Subtype", out var subtypeValue) &&
                           subtypeValue is CosName name
                ? name.Text
                : null;
            result.Add(subtype == "Image"
                ? new PdXImageModelAdapter(xobject)
                : subtype == "Form"
                    ? new PdXFormModelAdapter(xobject)
                    : new PdXObjectModelAdapter(xobject));
        }
        return result.AsReadOnly();
    }

    public string? Getentries() => string.Join("&", _resources.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdXObjectModelAdapter : GenericModelObject, IPDXObject
{
    private readonly CosDictionary _xobject;

    public PdXObjectModelAdapter(CosDictionary xobject) : base("PDXObject")
    {
        _xobject = xobject;
    }

    public bool? GetisInherited() => null;
    public string? GetSubtype()
    {
        if (_xobject.TryGetValue("Subtype", out var value) &&
            value is CosName name)
            return name.Text;
        return null;
    }
    public bool? GetcontainsOPI() => _xobject.TryGetValue("OPI", out _);
    public bool? GetcontainsSMask() => _xobject.TryGetValue("SMask", out _);
    public string? Getentries() => string.Join("&", _xobject.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdXImageModelAdapter : GenericModelObject, IPDXImage
{
    private readonly CosDictionary _image;

    public PdXImageModelAdapter(CosDictionary image) : base("PDXImage")
    {
        _image = image;
    }

    public bool? GetInterpolate()
    {
        if (!_image.TryGetValue("Interpolate", out var value))
            return null;
        return value is CosBoolean boolean ? boolean.Value : null;
    }
    public bool? GetcontainsAlternates() => _image.TryGetValue("Alternates", out _);
    public long? GetBitsPerComponent() =>
        _image.TryGetValue("BitsPerComponent", out var value) &&
        value is CosInteger integer ? integer.Value : null;
    public bool? GetisMask()
    {
        if (!_image.TryGetValue("ImageMask", out var value))
            return false;
        return value is CosBoolean boolean && boolean.Value;
    }
    public bool? GetisInherited() => null;
    public string? GetSubtype() =>
        _image.TryGetValue("Subtype", out var value) &&
        value is CosName name ? name.Text : "Image";
    public bool? GetcontainsOPI() => _image.TryGetValue("OPI", out _);
    public bool? GetcontainsSMask() => _image.TryGetValue("SMask", out _);
    public string? Getentries() => string.Join("&", _image.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdXFormModelAdapter : GenericModelObject, IPDXForm
{
    private readonly CosDictionary _form;

    public PdXFormModelAdapter(CosDictionary form) : base("PDXForm")
    {
        _form = form;
    }

    public string? GetSubtype2() =>
        _form.TryGetValue("Subtype2", out var value) &&
        value is CosName name ? name.Text : null;
    public bool? GetcontainsPS() => _form.TryGetValue("PS", out _);
    public bool? GetcontainsRef() => _form.TryGetValue("Ref", out _);
    public bool? GetisUniqueSemanticParent() => null;
    public bool? GetisInherited() => null;
    public string? GetSubtype() =>
        _form.TryGetValue("Subtype", out var value) &&
        value is CosName name ? name.Text : "Form";
    public bool? GetcontainsOPI() => _form.TryGetValue("OPI", out _);
    public bool? GetcontainsSMask() => _form.TryGetValue("SMask", out _);
    public string? Getentries() => string.Join("&", _form.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdContentStreamModelAdapter : GenericModelObject, IPDContentStream
{
    private readonly PdfContentStream _stream;

    public PdContentStreamModelAdapter(PdfContentStream stream) : base("PDContentStream")
    {
        _stream = stream;
    }

    public static IPDContentStream FromParserValue(PdfContentStream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new PdContentStreamModelAdapter(stream);
    }

    public string? GetundefinedResourceNames() => null;
    public string? GetinheritedResourceNames() => null;
    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "operators" => _stream.GetOperators()
                .Select(operatorData =>
                    (IModelObject)new PdOperatorModelAdapter(operatorData))
                .ToArray(),
            "inlineImages" => _stream.GetInlineImages()
                .Select(image => (IModelObject)new PdInlineImageModelAdapter(image))
                .ToArray(),
            _ => base.GetLinkedObjects(linkName)
        };
    public string? Getentries() => null;
    public string? GetobjectKey() => null;
}

public sealed class PdOperatorModelAdapter : GenericModelObject
{
    private readonly VeraPdf.Parser.Pd.PdfContentOperator _operator;

    public PdOperatorModelAdapter(VeraPdf.Parser.Pd.PdfContentOperator operatorData)
        : base(operatorData.Name switch
        {
            "Tj" => "Op_Tj",
            "Tf" => "Op_Tf",
            "BT" => "Op_BT",
            "ET" => "Op_ET",
            "BMC" => "Op_BMC",
            "BDC" => "Op_BDC",
            "EMC" => "Op_EMC",
            "m" => "Op_m",
            "l" => "Op_l",
            "S" => "Op_S",
            _ => "Op_Undefined"
        })
    {
        _operator = operatorData;
    }

    public string? GetOperatorName() => _operator.Name;
    public string? GetShowString() =>
        _operator.Name == "Tj" && _operator.Operands.FirstOrDefault()?.Text is { } text
            ? text
            : null;
    public string? GetFontName() =>
        _operator.Name == "Tf" && _operator.Operands.FirstOrDefault()?.Text is { } name
            ? name
            : null;
    public double? GetSize() =>
        _operator.Name == "Tf" && _operator.Operands.Count >= 2
            ? _operator.Operands[1].Real ??
              (_operator.Operands[1].Integer is long integer ? integer : null)
            : null;
    public string? GetTag() =>
        _operator.Name is "BMC" or "BDC" &&
        _operator.Operands.FirstOrDefault()?.Text is { } tag
            ? tag
            : null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "usedGlyphs" => GetGlyphs(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetGlyphs()
    {
        if (_operator.Name != "Tj")
            return Array.Empty<IModelObject>();
        var showString = _operator.Operands.FirstOrDefault()?.Text;
        if (showString is null)
            return Array.Empty<IModelObject>();
        var result = new List<IModelObject>();
        foreach (var character in showString)
        {
            result.Add(new PdGlyphModelAdapter(
                null,
                null,
                null,
                null,
                null,
                character.ToString()));
        }
        return result.AsReadOnly();
    }
}

public sealed class PdGlyphModelAdapter : GenericModelObject, IGlyph
{
    private readonly string? _name;
    private readonly double? _widthFromDictionary;
    private readonly double? _widthFromFontProgram;
    private readonly bool? _isGlyphPresent;
    private readonly string? _toUnicode;
    private readonly long? _renderingMode;

    public PdGlyphModelAdapter(
        string? name,
        double? widthFromDictionary,
        double? widthFromFontProgram,
        bool? isGlyphPresent,
        long? renderingMode,
        string? toUnicode) : base("Glyph")
    {
        _name = name;
        _widthFromDictionary = widthFromDictionary;
        _widthFromFontProgram = widthFromFontProgram;
        _isGlyphPresent = isGlyphPresent;
        _renderingMode = renderingMode;
        _toUnicode = toUnicode;
    }

    public string? Getname() => _name;
    public double? GetwidthFromDictionary() => _widthFromDictionary;
    public double? GetwidthFromFontProgram() => _widthFromFontProgram;
    public bool? GetisGlyphPresent() => _isGlyphPresent;
    public string? GettoUnicode() => _toUnicode;
    public long? GetrenderingMode() => _renderingMode;
    public bool? GetunicodePUA()
    {
        if (_toUnicode is null)
            return null;
        foreach (var rune in _toUnicode.EnumerateRunes())
        {
            var value = rune.Value;
            if ((value >= 0xE000 && value <= 0xF8FF) ||
                (value >= 0xF0000 && value <= 0xFFFFD) ||
                (value >= 0x100000 && value <= 0x10FFFD))
                return true;
        }
        return false;
    }
    public bool? GetactualTextPresent() => null;
    public bool? GetaltPresent() => null;
    public bool? GetisRealContent() => true;
}

public sealed class PdInlineImageModelAdapter : GenericModelObject, IPDInlineImage
{
    private readonly VeraPdf.Parser.Pd.PdfInlineImage _image;

    public PdInlineImageModelAdapter(VeraPdf.Parser.Pd.PdfInlineImage image)
        : base("PDInlineImage")
    {
        _image = image;
    }

    public bool? GetInterpolate()
    {
        if (!_image.Dictionary.TryGetValue("Interpolate", out var value))
            return _image.Dictionary.TryGetValue("I", out var i) && i is CosBoolean b
                ? b.Value
                : null;
        return value is CosBoolean boolean ? boolean.Value : null;
    }
    public bool? GetcontainsAlternates() =>
        _image.Dictionary.TryGetValue("Alternates", out _);
    public long? GetBitsPerComponent() =>
        _image.Dictionary.TryGetValue("BitsPerComponent", out var value) &&
        value is CosInteger integer
            ? integer.Value
            : null;
    public bool? GetisMask()
    {
        if (!_image.Dictionary.TryGetValue("ImageMask", out var value))
            return false;
        return value is CosBoolean boolean && boolean.Value;
    }
    public string? GetSubtype() => "Image";
    public bool? GetcontainsOPI() => false;
    public bool? GetcontainsSMask() =>
        _image.Dictionary.TryGetValue("SMask", out _);
    public bool? GetisInherited() => null;
    public long? GetL() => _image.Dictionary.TryGetValue("Length", out var value) &&
                         value is CosInteger integer
                             ? integer.Value
                             : _image.RawData.Length;
    public long? GetstreamLength() => _image.RawData.Length;
    public string? Getentries() => string.Join("&", _image.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "F"
            ? _image.Dictionary.TryGetValue("Filter", out var filter)
                ? [CosObjectModelAdapter.FromParserValue(filter, null)]
                : Array.Empty<IModelObject>()
            : base.GetLinkedObjects(linkName);
}

public sealed class PdAnnotModelAdapter : GenericModelObject, IPDAnnot
{
    private readonly PdfAnnotation _annotation;
    private readonly PdfDocument? _document;

    internal PdAnnotModelAdapter(PdfAnnotation annotation, PdfDocument document) : base("PDAnnot")
    {
        _annotation = annotation;
        _document = document;
    }

    public static IPDAnnot FromParserValue(PdfAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return new PdAnnotModelAdapter(annotation, null!);
    }

    public string? GetSubtype() => _annotation.GetName("Subtype");
    public double? GetCA() => _annotation.GetReal("CA");
    public long? GetF() => _annotation.GetInteger("F");
    public string? GetAP()
    {
        if (!_annotation.Dictionary.TryGetValue("AP", out var value) || _document is null)
            return null;
        var appearance = _document.Reader.ResolveDictionary(value);
        return appearance is null ? null : string.Join("&", appearance.Entries.Keys);
    }
    public bool? GetcontainsAppearances()
    {
        if (!_annotation.Dictionary.TryGetValue("AP", out var value) || _document is null)
            return false;
        return _document.Reader.ResolveDictionary(value) is not null;
    }
    public string? GetFT() => _annotation.GetName("FT");
    public string? GetN_type()
    {
        if (!_annotation.Dictionary.TryGetValue("AP", out var value) || _document is null)
            return null;
        var appearance = _document.Reader.ResolveDictionary(value);
        if (appearance is null || !appearance.TryGetValue("N", out var normal))
            return null;
        var resolved = _document.Reader.ResolveReference(normal);
        return resolved switch
        {
            CosStream => "stream",
            CosDictionary => "dictionary",
            _ => null
        };
    }
    public bool? GetcontainsC() => _annotation.Dictionary.TryGetValue("C", out _);
    public bool? GetcontainsIC() => _annotation.Dictionary.TryGetValue("IC", out _);
    public double? Getwidth()
    {
        var rect = ReadRect();
        return rect is null ? null : Math.Abs(rect[2] - rect[0]);
    }
    public double? Getheight()
    {
        var rect = ReadRect();
        return rect is null ? null : Math.Abs(rect[3] - rect[1]);
    }
    public bool? GetcontainsA() => _annotation.Dictionary.TryGetValue("A", out _);
    public bool? GetcontainsAA() => _annotation.Dictionary.TryGetValue("AA", out _);
    public string? GetstructParentType() => null;
    public string? GetstructParentStandardType() => null;
    public string? GetstructParentObjectKey() => null;
    public bool? GetcontainsLang() => _annotation.Dictionary.TryGetValue("Lang", out _);
    public string? GetContents() => _annotation.Get("Contents") is CosString value
        ? value.Text
        : null;
    public string? GetAlt() => null;
    public bool? GetisOutsideCropBox() => null;
    public bool? GetisArtifact() => null;

    private double[]? ReadRect()
    {
        if (_document is null || !_annotation.Dictionary.TryGetValue("Rect", out var value))
            return null;
        var rect = _document.Reader.ResolveReference(value) as CosArray;
        if (rect is null || rect.Values.Count < 4)
            return null;
        var result = new double[4];
        for (var index = 0; index < 4; index++)
        {
            result[index] = rect.Values[index] switch
            {
                CosInteger integer => integer.Value,
                CosReal real => real.Value,
                _ => double.NaN
            };
            if (double.IsNaN(result[index]))
                return null;
        }
        return result;
    }

    public string? Getentries() => string.Join("&", _annotation.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdDestinationModelAdapter : GenericModelObject, IPDDestination
{
    private readonly CosValue _destination;

    public PdDestinationModelAdapter(CosValue destination)
        : base("PDDestination")
    {
        _destination = destination;
    }

    public bool? GetisStructDestination()
    {
        if (_destination is not CosArray destination)
            return false;
        return destination.Values.Count >= 2 &&
               destination.Values[0] is CosIndirectReference;
    }

    public string? Getentries() => _destination switch
    {
        CosArray array => $"[{array.Values.Count}]",
        CosName name => name.Text,
        _ => null
    };
    public string? GetobjectKey() => null;
}

public sealed class PdLinkAnnotModelAdapter : GenericModelObject
{
    private readonly PdfAnnotation _annotation;
    private readonly PdfDocument _document;

    public PdLinkAnnotModelAdapter(PdfAnnotation annotation, PdfDocument document)
        : base("PDLinkAnnot")
    {
        _annotation = annotation;
        _document = document;
    }

    public string? GetstructDestinationKey() => null;
    public string? GetdifferentTargetAnnotObjectKey() => null;
    public string? GetdifferentTargetAnnotDestinationKey() => null;
    public string? Getentries() => string.Join("&", _annotation.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Dest" => GetDestination(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetDestination()
    {
        if (!_annotation.Dictionary.TryGetValue("Dest", out var destination))
        {
            if (!_annotation.Dictionary.TryGetValue("A", out var actionValue))
                return Array.Empty<IModelObject>();
            var action = _document.Reader.ResolveDictionary(actionValue);
            if (action is null || !action.TryGetValue("D", out destination))
                return Array.Empty<IModelObject>();
        }
        var resolved = _document.Reader.ResolveReference(destination);
        return resolved is null
            ? Array.Empty<IModelObject>()
            : [new PdDestinationModelAdapter(resolved)];
    }
}

public sealed class PdFontModelAdapter : GenericModelObject, IPDFont, IPDType1Font, IPDSimpleFont
{
    private readonly PdfFont _font;
    private readonly PdfDocument _document;

    internal PdFontModelAdapter(PdfFont font, PdfDocument document) : base("PDFont")
    {
        _font = font;
        _document = document;
    }

    public new string? GetType() => _font.Dictionary.TryGetValue("Type", out var value) &&
        value is CosName name ? name.Text : null;
    public bool? GetisInherited() => null;
    public string? GetSubtype() => _font.Subtype;
    public string? GetfontName() => _font.BaseFont;
    public bool? GetisSymbolic()
    {
        if (_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor) &&
            _document.Reader.ResolveDictionary(descriptor)?.TryGetValue("Flags", out var flags) == true &&
            flags is CosInteger integer)
            return (integer.Value & 4) != 0 && (integer.Value & 32) == 0;
        return null;
    }
    public long? GetrenderingMode() => null;
    public bool? GetcontainsFontFile()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return false;
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        return dictionary is not null &&
            dictionary.Entries.Keys.Any(key => key is "FontFile" or "FontFile2" or "FontFile3");
    }
    public string? GetfontFileSubtype()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return null;
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        if (dictionary is null)
            return null;
        foreach (var key in new[] { "FontFile", "FontFile2", "FontFile3" })
        {
            if (dictionary.TryGetValue(key, out var value))
            {
                var stream = _document.Reader.ResolveReference(value);
                if (stream is CosStream cosStream &&
                    cosStream.Dictionary.TryGetValue("Subtype", out var subtype) &&
                    subtype is CosName name)
                    return name.Text;
                return null;
            }
        }
        return null;
    }
    public bool? GetisItalic()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return null;
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        if (dictionary?.TryGetValue("ItalicAngle", out var angle) == true)
        {
            var value = angle switch
            {
                CosInteger integer => (double)integer.Value,
                CosReal real => real.Value,
                _ => 0
            };
            return value != 0;
        }
        return null;
    }
    public string? Getentries() => string.Join("&", _font.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
    public string? GetCharSet()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return null;
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        if (dictionary?.TryGetValue("CharSet", out var value) == true &&
            value is CosName name)
            return name.Text;
        if (dictionary?.TryGetValue("CharSet", out value) == true &&
            value is CosString text)
            return text.Text;
        return null;
    }
    public bool? GetcharSetListsAllGlyphs() => null;
    public bool? GetisStandard()
    {
        var name = _font.BaseFont;
        return name is null
            ? null
            : name is "Courier" or "Courier-Bold" or "Courier-Oblique" or "Courier-BoldOblique"
              or "Helvetica" or "Helvetica-Bold" or "Helvetica-Oblique" or "Helvetica-BoldOblique"
              or "Times-Roman" or "Times-Bold" or "Times-Italic" or "Times-BoldItalic"
              or "Symbol" or "ZapfDingbats";
    }
    public long? GetFirstChar() =>
        _font.Dictionary.TryGetValue("FirstChar", out var value) &&
        value is CosInteger integer ? integer.Value : null;
    public long? GetLastChar() =>
        _font.Dictionary.TryGetValue("LastChar", out var value) &&
        value is CosInteger integer ? integer.Value : null;
    public long? GetWidths_size()
    {
        if (!_font.Dictionary.TryGetValue("Widths", out var value) ||
            value is not CosArray widths)
            return null;
        return widths.Values.Count;
    }
    public string? GetEncoding()
    {
        if (!_font.Dictionary.TryGetValue("Encoding", out var value))
            return null;
        return value switch
        {
            CosName name => name.Text,
            CosDictionary dictionary when dictionary.TryGetValue("BaseEncoding", out var baseEncoding) &&
                                          baseEncoding is CosName baseName => baseName.Text,
            _ => null
        };
    }
    public bool? GetcontainsDifferences()
    {
        if (!_font.Dictionary.TryGetValue("Encoding", out var value) ||
            value is not CosDictionary dictionary)
            return false;
        return dictionary.TryGetValue("Differences", out _);
    }
}

internal sealed class PdMetadataModelAdapter : GenericModelObject, IPDMetadata
{
    private readonly PdfMetadata _metadata;
    private readonly PdfDocumentReader _reader;
    private readonly bool _isCatalog;

    public PdMetadataModelAdapter(PdfMetadata metadata, PdfDocumentReader reader, bool isCatalog) : base("PDMetadata")
    {
        _metadata = metadata;
        _reader = reader;
        _isCatalog = isCatalog;
    }

    public string? GetFilter() => null;
    public bool? GetisCatalogMetadata() => _isCatalog;
    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "stream" => [],
            "XMPPackage" => [],
            _ => base.GetLinkedObjects(linkName)
        };
    public string? Getentries() => null;
    public string? GetobjectKey() => null;
}

internal sealed class PdStructTreeRootModelAdapter : GenericModelObject, IPDStructTreeRoot
{
    private readonly PdfStructure _structure;
    private readonly PdfDocumentReader _reader;
    private readonly CosDictionary? _roleMap;

    public PdStructTreeRootModelAdapter(PdfStructure structure, PdfDocumentReader reader) : base("PDStructTreeRoot")
    {
        _structure = structure;
        _reader = reader;
        _roleMap = structure.Dictionary.TryGetValue("RoleMap", out var roleMapValue)
            ? reader.ResolveDictionary(roleMapValue)
            : null;
    }
    public string? GetkidsStandardTypes()
    {
        var types = GetChildren()
            .Select(child => child.GetstandardType())
            .Where(type => type is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return types.Length == 0 ? null : string.Join("&", types);
    }
    public bool? GethasContentItems() =>
        GetChildren().Any(child => child.GethasContentItems() == true);
    public string? GetfirstChildStandardTypeNamespaceURL() => null;
    public string? Getentries() => string.Join("&", _structure.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "K" => GetChildren().Cast<IModelObject>().ToArray(),
            "roleMapNames" => _roleMap is null
                ? Array.Empty<IModelObject>()
                : _roleMap.Entries.Keys
                    .Select(CosNameModelAdapter.FromInternalRepresentation)
                    .Cast<IModelObject>()
                    .ToArray(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<PdStructElemModelAdapter> GetChildren()
    {
        if (!_structure.Dictionary.TryGetValue("K", out var kValue))
            return Array.Empty<PdStructElemModelAdapter>();
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosDictionary dictionary)
            return [PdStructElemModelAdapter.FromParserValue(dictionary, _reader, _roleMap) as PdStructElemModelAdapter
                ?? throw new InvalidOperationException("Structure element adapter creation failed.")];
        if (resolved is not CosArray array)
            return Array.Empty<PdStructElemModelAdapter>();
        var result = new List<PdStructElemModelAdapter>();
        foreach (var item in array.Values)
        {
            var child = _reader.ResolveDictionary(item);
            if (child is not null)
                result.Add(PdStructElemModelAdapter.FromParserValue(child, _reader, _roleMap) as PdStructElemModelAdapter
                    ?? throw new InvalidOperationException("Structure element adapter creation failed."));
        }
        return result.AsReadOnly();
    }
}
