using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.PDLayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Fonts;
using VeraPdf.Parser.Parser;
using VeraPdf.Parser.Pd;
using VeraPdf.Model.Operator;
using VeraPdf.Library.Validation.Gf.Model.Cos;
using VeraPdf.Library.Accessibility;
using VeraPdf.Model.External;
using VeraPdf.Model.CosLayer;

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

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName)
    {
        if (linkName != "destProfile")
            return base.GetLinkedObjects(linkName);
        if (!_intent.TryGetValue("DestOutputProfile", out var value) ||
            _reader.ResolveReference(value) is not CosStream stream)
            return Array.Empty<IModelObject>();
        return [new IccOutputProfileModelAdapter(stream, _intent)];
    }

    public string? Getentries() => string.Join("&", _intent.Entries.Keys);
    public string? GetobjectKey() => null;
}

internal sealed class IccOutputProfileModelAdapter : GenericModelObject, IICCOutputProfile
{
    private readonly CosStream _stream;
    private readonly CosDictionary _intent;

    public IccOutputProfileModelAdapter(CosStream stream, CosDictionary intent)
        : base("ICCOutputProfile")
    {
        _stream = stream;
        _intent = intent;
    }

    public long? GetN() =>
        _stream.Dictionary.TryGetValue("N", out var value) && value is CosInteger integer
            ? integer.Value
            : null;

    public string? GetdeviceClass() => GetHeaderText(12);
    public string? GetcolorSpace() => GetHeaderText(16);

    public double? Getversion()
    {
        var data = _stream.RawData;
        return HasIccHeader(data) ? data[8] + data[9] / 100d : null;
    }

    public bool? GetisValid() => null;

    public string? GetS() =>
        _intent.TryGetValue("S", out var value) && value is CosName name ? name.Text : null;

    private string? GetHeaderText(int offset)
    {
        var data = _stream.RawData;
        return HasIccHeader(data)
            ? System.Text.Encoding.ASCII.GetString(data, offset, 4)
            : null;
    }

    private static bool HasIccHeader(byte[] data) =>
        data.Length >= 128 && data.AsSpan(36, 4).SequenceEqual("acsp"u8);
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
            ? _intents.Select(intent => (IModelObject) new PdOutputIntentModelAdapter(intent, _reader)).ToArray()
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
                type is CosName {Text: "XRef"})
                return true;
        }

        return false;
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Pages" or "pages" => _document.Pages.Select((page, index) =>
                (IModelObject) new PdPageModelAdapter(page, _document, index)).ToArray(),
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

    public bool? GethasConsistentParentTreeMcids() =>
        PdfPageStructureConsistency.HasConsistentParentTreeMcids(_page, _document);

    public string? GetTabs() => _page.GetName("Tabs");
    public string? Getorientation() => PdDocumentModelAdapter.GetPageOrientation(_page, _document);
    public string? GetoutputColorSpace() => null;
    public long? GetpageNumber() => _pageNumber;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Annotations" or "Annots" => _page.GetAnnotations(_document)
                .Select(annotation => PdAnnotModelAdapter.CreateForParserValue(annotation, _document))
                .ToArray(),
            "AA" => _page.Dictionary.TryGetValue("AA", out var additionalActionsValue) &&
                    _document.Reader.ResolveDictionary(additionalActionsValue) is { } additionalActions
                ? [new PdAdditionalActionsModelAdapter(additionalActions, _document.Reader, null)]
                : Array.Empty<IModelObject>(),
            "Resources" => _page.GetResources(_document) is { } resources
                ? [new PdResourcesModelAdapter(resources, _document)]
                : Array.Empty<IModelObject>(),
            "ContentStreams" or "Contents" => _page.GetContents(_document)
                .Select(stream => (IModelObject) new PdContentStreamModelAdapter(
                    stream,
                    GetNamedPropertyResources(),
                    _document.Reader,
                    _document,
                    _page.GetResources(_document)?.Dictionary))
                .ToArray(),
            _ => base.GetLinkedObjects(linkName)
        };

    private CosDictionary? GetNamedPropertyResources()
    {
        var resources = _page.GetResources(_document);
        return resources is not null &&
               resources.Dictionary.TryGetValue("Properties", out var value)
            ? _document.Reader.ResolveDictionary(value)
            : null;
    }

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
                .Select(font => (IModelObject) PdFontModelAdapter.FromParserValue(font!, _document))
                .ToArray(),
            "XObjects" or "xobjects" => GetXObjects(),
            _ => base.GetLinkedObjects(linkName)
        };

    internal IReadOnlyList<CosDictionary> GetXObjectDictionaries()
    {
        return GetXObjectEntries()
            .Select(entry => entry.Dictionary)
            .ToArray();
    }

    private IReadOnlyList<(CosDictionary Dictionary, CosStream? Stream)> GetXObjectEntries()
    {
        if (!_resources.Dictionary.TryGetValue("XObject", out var xobjectValue))
            return Array.Empty<(CosDictionary, CosStream?)>();
        var resolved = _document.Reader.ResolveReference(xobjectValue);
        if (resolved is not CosDictionary dictionaries)
            return Array.Empty<(CosDictionary, CosStream?)>();
        var result = new List<(CosDictionary Dictionary, CosStream? Stream)>();
        foreach (var value in dictionaries.Entries.Values)
        {
            var resolvedXObject = _document.Reader.ResolveReference(value);
            if (resolvedXObject is CosStream stream)
                result.Add((stream.Dictionary, stream));
            else if (resolvedXObject is CosDictionary dictionary)
                result.Add((dictionary, null));
        }

        return result.AsReadOnly();
    }

    private IReadOnlyList<IModelObject> GetXObjects()
    {
        var result = new List<IModelObject>();
        foreach (var entry in GetXObjectEntries())
        {
            var subtype = entry.Dictionary.TryGetValue("Subtype", out var subtypeValue) &&
                          subtypeValue is CosName name
                ? name.Text
                : null;
            result.Add(subtype == "Image"
                ? new PdXImageModelAdapter(
                    entry.Dictionary,
                    _document.Reader,
                    entry.Stream is not null,
                    resources: _resources)
                : subtype == "Form"
                    ? new PdXFormModelAdapter(
                        entry.Dictionary,
                        entry.Stream,
                        _document,
                        _resources.Dictionary)
                    : new PdXObjectModelAdapter(entry.Dictionary));
        }

        return result.AsReadOnly();
    }

    public string? Getentries() => string.Join("&", _resources.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdAcroFormModelAdapter : GenericModelObject, IPDAcroForm
{
    private readonly CosDictionary _form;
    private readonly PdfDocumentReader _reader;

    public PdAcroFormModelAdapter(CosDictionary form, PdfDocumentReader reader) : base("PDAcroForm")
    {
        _form = form;
        _reader = reader;
    }

    public bool? GetNeedAppearances()
    {
        if (!_form.TryGetValue("NeedAppearances", out var value))
            return null;
        return (_reader.ResolveReference(value) as CosBoolean)?.Value;
    }

    public bool? GetcontainsXFA() => _form.TryGetValue("XFA", out _);
    public string? GetdynamicRender() => null;
    public string? Getentries() => string.Join("&", _form.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "formFields"
            ? GetFields()
            : base.GetLinkedObjects(linkName);

    private IReadOnlyList<IModelObject> GetFields()
    {
        if (!_form.TryGetValue("Fields", out var value))
            return Array.Empty<IModelObject>();
        var resolved = _reader.ResolveReference(value);
        if (resolved is not CosArray array)
            return Array.Empty<IModelObject>();
        var result = new List<IModelObject>();
        foreach (var item in array.Values)
            if (_reader.ResolveDictionary(item) is { } field)
                result.Add(PdFormFieldModelAdapter.Create(field, _reader));
        return result.AsReadOnly();
    }
}

public class PdFormFieldModelAdapter : GenericModelObject, IPDFormField
{
    private readonly CosDictionary _field;
    protected readonly PdfDocumentReader Reader;

    protected PdFormFieldModelAdapter(CosDictionary field, PdfDocumentReader reader, string objectType)
        : base(objectType)
    {
        _field = field;
        Reader = reader;
    }

    public static IModelObject Create(CosDictionary field, PdfDocumentReader reader)
    {
        var ft = field.TryGetValue("FT", out var value) &&
                 reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
        return ft == "Tx"
            ? new PdTextFieldModelAdapter(field, reader)
            : ft == "Sig"
                ? new PdSignatureFieldModelAdapter(field, reader)
                : new PdFormFieldModelAdapter(field, reader, "PDFormField");
    }

    public string? GetFT() =>
        _field.TryGetValue("FT", out var value) &&
        Reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;

    public bool? GetcontainsAA() => _field.TryGetValue("AA", out _);
    public bool? GetcontainsLang() => _field.TryGetValue("Lang", out _);

    public string? GetTU()
    {
        var dictionary = _field;
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        while (visited.Add(dictionary))
        {
            if (dictionary.TryGetValue("TU", out var value) &&
                Reader.ResolveReference(value) is CosString text)
                return text.Text;
            if (!dictionary.TryGetValue("Parent", out var parentValue) ||
                Reader.ResolveDictionary(parentValue) is not { } parent)
                break;
            dictionary = parent;
        }

        return null;
    }

    public long? GetFf()
    {
        if (!_field.TryGetValue("Ff", out var value))
            return null;
        return (Reader.ResolveReference(value) as CosInteger)?.Value;
    }

    public string? Getentries() => string.Join("&", _field.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "AA" => _field.TryGetValue("AA", out var value) &&
                    Reader.ResolveDictionary(value) is { } aa
                ? [new PdAdditionalActionsModelAdapter(aa, Reader, "PDFormField")]
                : Array.Empty<IModelObject>(),
            "Kids" => GetKids(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetKids()
    {
        if (!_field.TryGetValue("Kids", out var value) ||
            Reader.ResolveReference(value) is not CosArray array)
            return Array.Empty<IModelObject>();
        var result = new List<IModelObject>();
        foreach (var item in array.Values)
            if (Reader.ResolveDictionary(item) is { } kid)
                result.Add(Create(kid, Reader));
        return result.AsReadOnly();
    }
}

public sealed class PdTextFieldModelAdapter : PdFormFieldModelAdapter, IPDTextField
{
    private readonly CosDictionary _field;

    public PdTextFieldModelAdapter(CosDictionary field, PdfDocumentReader reader)
        : base(field, reader, "PDTextField")
    {
        _field = field;
    }

    private string? ReadString(string key) =>
        _field.TryGetValue(key, out var value) &&
        Reader.ResolveReference(value) is CosString text
            ? text.Text
            : null;

    public string? GetV() => ReadString("V");
    public string? GetRV() => ReadString("RV");
    public bool? GetcontainsRV() => _field.TryGetValue("RV", out _);
}

public sealed class PdSignatureFieldModelAdapter : PdFormFieldModelAdapter, IPDSignatureField
{
    private readonly CosDictionary _field;

    public PdSignatureFieldModelAdapter(CosDictionary field, PdfDocumentReader reader)
        : base(field, reader, "PDSignatureField")
    {
        _field = field;
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "V" && _field.TryGetValue("V", out var value) &&
        Reader.ResolveDictionary(value) is { } signature
            ? [new PdSignatureModelAdapter(signature, Reader)]
            : base.GetLinkedObjects(linkName);
}

public sealed class PdExtGStateModelAdapter : GenericModelObject, IPDExtGState
{
    private readonly CosDictionary _state;
    private readonly PdfDocumentReader _reader;

    public PdExtGStateModelAdapter(CosDictionary state, PdfDocumentReader reader) : base("PDExtGState")
    {
        _state = state;
        _reader = reader;
    }

    public string? GetTR2NameValue() => ReadName("TR2");
    public bool? GetcontainsTR() => _state.TryGetValue("TR", out _);
    public bool? GetcontainsTR2() => _state.TryGetValue("TR2", out _);
    public bool? GetcontainsHTP() => _state.TryGetValue("HT", out var value) && value is CosName;

    public bool? GetcontainsHTO() => _state.TryGetValue("HT", out var value) &&
                                     _reader.ResolveReference(value) is CosDictionary;

    public string? GetSMaskNameValue()
    {
        if (!_state.TryGetValue("SMask", out var value))
            return null;
        var resolved = _reader.ResolveReference(value);
        return resolved is CosName name ? name.Text : resolved is CosDictionary ? "Custom" : null;
    }

    public bool? GetcontainsSMask() => _state.TryGetValue("SMask", out _);
    public bool? GetcontainsBM() => _state.TryGetValue("BM", out _);
    public string? GetBMNameValue() => ReadName("BM");
    public double? Getca() => ReadReal("ca");
    public double? GetCA() => ReadReal("CA");
    public bool? GetisInherited() => null;
    public string? Getentries() => string.Join("&", _state.Entries.Keys);
    public string? GetobjectKey() => null;

    private string? ReadName(string key) =>
        _state.TryGetValue(key, out var value) && _reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;

    private double? ReadReal(string key)
    {
        if (!_state.TryGetValue(key, out var value))
            return null;
        return _reader.ResolveReference(value) switch
        {
            CosReal real => real.Value,
            CosInteger integer => integer.Value,
            _ => null
        };
    }
}

public sealed class PdGroupModelAdapter : GenericModelObject, IPDGroup
{
    private readonly CosDictionary _group;
    private readonly PdfDocumentReader _reader;

    public PdGroupModelAdapter(CosDictionary group, PdfDocumentReader reader) : base("PDGroup")
    {
        _group = group;
        _reader = reader;
    }

    public string? GetS() =>
        _group.TryGetValue("S", out var value) && _reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;

    public string? Getentries() => string.Join("&", _group.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdHalftoneModelAdapter : GenericModelObject, IPDHalftone
{
    private readonly CosValue _halftone;
    private readonly PdfDocumentReader _reader;

    public PdHalftoneModelAdapter(CosValue halftone, PdfDocumentReader reader) : base("PDHalftone")
    {
        _halftone = halftone;
        _reader = reader;
    }

    public long? GetHalftoneType()
    {
        var dictionary = _reader.ResolveDictionary(_halftone);
        return dictionary?.TryGetValue("HalftoneType", out var value) == true &&
               _reader.ResolveReference(value) is CosInteger integer
            ? integer.Value
            : null;
    }

    public string? GetHalftoneName() => _halftone is CosName name ? name.Text : null;

    public string? GetcolorantName()
    {
        var dictionary = _reader.ResolveDictionary(_halftone);
        return dictionary?.TryGetValue("Colorant", out var value) == true &&
               _reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
    }

    public string? GetTransferFunction()
    {
        var dictionary = _reader.ResolveDictionary(_halftone);
        if (dictionary is null)
            return null;
        if (!dictionary.TryGetValue("TR", out var value))
            return null;
        return _reader.ResolveReference(value) switch
        {
            CosName name => name.Text,
            CosDictionary => "Custom",
            _ => null
        };
    }

    public string? Getentries() => _reader.ResolveDictionary(_halftone) is { } dictionary
        ? string.Join("&", dictionary.Entries.Keys)
        : null;

    public string? GetobjectKey() => null;
}

public sealed class PdOcConfigModelAdapter : GenericModelObject, IPDOCConfig
{
    private readonly CosDictionary _config;
    private readonly PdfDocumentReader _reader;

    public PdOcConfigModelAdapter(CosDictionary config, PdfDocumentReader reader) : base("PDOCConfig")
    {
        _config = config;
        _reader = reader;
    }

    public string? GetName() => ReadName("Name");
    public bool? GethasDuplicateName() => null;

    public string? GetAS()
    {
        if (!_config.TryGetValue("AS", out var value) ||
            _reader.ResolveReference(value) is not CosArray array)
            return null;
        var events = new List<string>();
        foreach (var item in array.Values)
            if (_reader.ResolveDictionary(item)?.TryGetValue("Event", out var eventValue) == true &&
                _reader.ResolveReference(eventValue) is CosName name)
                events.Add(name.Text);
        return events.Count == 0 ? null : string.Join(" ", events);
    }

    public string? GetOCGsNotContainedInOrder() => null;
    public string? Getentries() => string.Join("&", _config.Entries.Keys);
    public string? GetobjectKey() => null;

    private string? ReadName(string key) =>
        _config.TryGetValue(key, out var value) && _reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
}

public sealed class PdPermsModelAdapter : GenericModelObject, IPDPerms
{
    private readonly CosDictionary _perms;

    public PdPermsModelAdapter(CosDictionary perms) : base("PDPerms")
    {
        _perms = perms;
    }

    public string? Getentries() => string.Join("&", _perms.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdSigRefModelAdapter : GenericModelObject, IPDSigRef
{
    private readonly CosDictionary _reference;
    private readonly PdfDocumentReader _reader;

    public PdSigRefModelAdapter(CosDictionary reference, PdfDocumentReader reader) : base("PDSigRef")
    {
        _reference = reference;
        _reader = reader;
    }

    public bool? GetpermsContainDocMDP() => _reader.ResolveDictionary(_reference)
        ?.TryGetValue("DocMDP", out _) == true;

    public string? Getentries() => string.Join("&", _reference.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdSignatureModelAdapter : GenericModelObject, IPDSignature
{
    private readonly CosDictionary _signature;
    private readonly PdfDocumentReader _reader;

    public PdSignatureModelAdapter(CosDictionary signature, PdfDocumentReader reader) : base("PDSignature")
    {
        _signature = signature;
        _reader = reader;
    }

    public bool? GetdoesByteRangeCoverEntireDocument() => null;
    public string? Getentries() => string.Join("&", _signature.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "Reference" => GetReferences(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetReferences()
    {
        if (!_signature.TryGetValue("Reference", out var value) ||
            _reader.ResolveReference(value) is not CosArray array)
            return Array.Empty<IModelObject>();
        return array.Values
            .Select(item => _reader.ResolveDictionary(item))
            .Where(reference => reference is not null)
            .Select(reference => (IModelObject) new PdSigRefModelAdapter(reference!, _reader))
            .ToArray();
    }
}

public sealed class Pd3DStreamModelAdapter : GenericModelObject, IPD3DStream
{
    private readonly CosDictionary _stream;
    private readonly PdfDocumentReader _reader;

    public Pd3DStreamModelAdapter(CosDictionary stream, PdfDocumentReader reader) : base("PD3DStream")
    {
        _stream = stream;
        _reader = reader;
    }

    public string? GetSubtype() =>
        _stream.TryGetValue("Subtype", out var value) && _reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;

    public string? Getentries() => string.Join("&", _stream.Entries.Keys);
    public string? GetobjectKey() => null;
}

public sealed class PdMediaClipModelAdapter : GenericModelObject, IPDMediaClip
{
    private readonly CosDictionary _clip;
    private readonly PdfDocumentReader _reader;

    public PdMediaClipModelAdapter(CosDictionary clip, PdfDocumentReader reader) : base("PDMediaClip")
    {
        _clip = clip;
        _reader = reader;
    }

    public string? GetCT() =>
        _clip.TryGetValue("CT", out var value) && _reader.ResolveReference(value) is CosString text
            ? text.Text
            : null;

    public string? GetAlt() => null;
    public bool? GethasCorrectAlt() => null;
    public string? Getentries() => string.Join("&", _clip.Entries.Keys);
    public string? GetobjectKey() => null;
}

public static class PdColorSpaceModelAdapter
{
    public static IModelObject? CreateForParserValue(
        CosValue value,
        PdfDocumentReader? reader = null,
        PdfResources? resources = null) =>
        Create(value, reader, resources, new HashSet<string>(StringComparer.Ordinal));

    private static IModelObject? Create(
        CosValue value,
        PdfDocumentReader? reader,
        PdfResources? resources,
        HashSet<string> aliases)
    {
        value = reader?.ResolveReference(value) ?? value;
        if (value is CosName name)
        {
            IModelObject? nameType = name.Text switch
            {
                "DeviceGray" or "G" => new PdDeviceGrayColorSpaceModelAdapter(),
                "DeviceRGB" or "RGB" => new PdDeviceRgbColorSpaceModelAdapter(),
                "DeviceCMYK" or "CMYK" => new PdDeviceCmykColorSpaceModelAdapter(),
                "Pattern" => new PdPatternColorSpaceModelAdapter(null, null),
                _ => null
            };
            if (nameType is not null)
                return nameType;

            if (resources is null || !aliases.Add(name.Text) ||
                !resources.Dictionary.TryGetValue("ColorSpace", out var resourceValue) ||
                (reader?.ResolveDictionary(resourceValue) ?? resourceValue as CosDictionary) is not { } colorSpaces ||
                !colorSpaces.TryGetValue(name.Text, out var aliasValue))
                return null;
            return Create(aliasValue, reader, resources, aliases);
        }

        if (value is not CosArray array || array.Values.Count == 0 ||
            (reader?.ResolveReference(array.Values[0]) ?? array.Values[0]) is not CosName familyName)
            return null;

        return familyName.Text switch
        {
            "CalGray" => new PdCalGrayColorSpaceModelAdapter(),
            "CalRGB" => new PdCalRgbColorSpaceModelAdapter(),
            "Lab" => new PdLabColorSpaceModelAdapter(),
            "Indexed" or "I" => new PdIndexedColorSpaceModelAdapter(
                CreateArrayColorSpace(array, 1, reader, resources, aliases)),
            "Separation" => new PdSeparationColorSpaceModelAdapter(
                GetSeparationName(array, reader),
                CreateArrayColorSpace(array, 2, reader, resources, aliases),
                CreateFunction(array, 3, reader)),
            "DeviceN" => new PdDeviceNColorSpaceModelAdapter(
                GetDeviceNComponents(array, reader),
                GetDeviceNNames(array, reader),
                CreateArrayColorSpace(array, 2, reader, resources, aliases),
                CreateFunction(array, 3, reader)),
            "ICCBased" => CreateIccBased(array, reader),
            "Pattern" => CreatePattern(array, reader, resources, aliases),
            _ => null
        };
    }

    private static IModelObject? CreateArrayColorSpace(
        CosArray array,
        int index,
        PdfDocumentReader? reader,
        PdfResources? resources,
        HashSet<string> aliases) =>
        array.Values.Count > index
            ? Create(array.Values[index], reader, resources, aliases)
            : null;

    private static IModelObject CreatePattern(
        CosArray array,
        PdfDocumentReader? reader,
        PdfResources? resources,
        HashSet<string> aliases)
    {
        var baseColorSpace = CreateArrayColorSpace(array, 1, reader, resources, aliases) as IPDColorSpace;
        return new PdPatternColorSpaceModelAdapter(baseColorSpace?.GetnrComponents(), baseColorSpace);
    }

    private static long? GetDeviceNComponents(CosArray array, PdfDocumentReader? reader)
    {
        if (array.Values.Count < 2 ||
            (reader?.ResolveReference(array.Values[1]) ?? array.Values[1]) is not CosArray names ||
            names.Values.Count == 0)
            return null;
        return names.Values.All(name => (reader?.ResolveReference(name) ?? name) is CosName)
            ? names.Values.Count
            : null;
    }

    private static IReadOnlyList<byte[]> GetDeviceNNames(CosArray array, PdfDocumentReader? reader)
    {
        if (array.Values.Count < 2 ||
            (reader?.ResolveReference(array.Values[1]) ?? array.Values[1]) is not CosArray names)
            return Array.Empty<byte[]>();

        return names.Values
            .Select(name => reader?.ResolveReference(name) ?? name)
            .OfType<CosName>()
            .Select(name => name.Name)
            .ToArray();
    }

    private static IModelObject? CreateFunction(
        CosArray array,
        int index,
        PdfDocumentReader? reader)
    {
        if (array.Values.Count <= index)
            return null;
        var value = reader?.ResolveReference(array.Values[index]) ?? array.Values[index];
        var dictionary = value switch
        {
            CosStream stream => stream.Dictionary,
            CosDictionary directDictionary => directDictionary,
            _ => null
        };
        if (dictionary is null ||
            !dictionary.TryGetValue("FunctionType", out var functionTypeValue) ||
            (reader?.ResolveReference(functionTypeValue) ?? functionTypeValue) is not CosInteger functionType ||
            functionType.Value is not (0 or 2 or 3 or 4))
            return null;
        return new PdfFunctionModelAdapter(dictionary, functionType.Value);
    }

    private static string? GetSeparationName(CosArray array, PdfDocumentReader? reader) =>
        array.Values.Count > 1 &&
        (reader?.ResolveReference(array.Values[1]) ?? array.Values[1]) is CosName name
            ? name.Text
            : null;

    private static IModelObject? CreateIccBased(CosArray array, PdfDocumentReader? reader)
    {
        if (array.Values.Count < 2)
            return null;
        var profileValue = array.Values[1];
        var profile = reader?.ResolveReference(profileValue) ?? profileValue;
        var dictionary = profile switch
        {
            CosStream stream => stream.Dictionary,
            CosDictionary directDictionary => directDictionary,
            _ => null
        };
        var components = dictionary is not null &&
                         dictionary.TryGetValue("N", out var value) &&
                         (reader?.ResolveReference(value) ?? value) is CosInteger integer &&
                         integer.Value is 1 or 3 or 4
            ? integer.Value
            : (long?) null;
        var icc = new IccInputProfileModelAdapter(profile as CosStream, dictionary, profileValue);
        return components == 4
            ? new PdIccBasedCmykColorSpaceModelAdapter(components, icc)
            : new PdIccBasedColorSpaceModelAdapter(components, icc);
    }

    private abstract class ColorSpaceModelAdapter(string objectType, long? components)
        : GenericModelObject(objectType), IPDColorSpace
    {
        public long? GetnrComponents() => components;
        public bool? GetisInherited() => null;
        public string? Getentries() => null;
        public string? GetobjectKey() => null;

        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            base.GetLinkedObjects(linkName);
    }

    private sealed class PdDeviceGrayColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDDeviceGray", 1), IPDDeviceGray;

    private sealed class PdDeviceRgbColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDDeviceRGB", 3), IPDDeviceRGB;

    private sealed class PdDeviceCmykColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDDeviceCMYK", 4), IPDDeviceCMYK;

    private sealed class PdCalGrayColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDCalGray", 1), IPDCalGray;

    private sealed class PdCalRgbColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDCalRGB", 3), IPDCalRGB;

    private sealed class PdLabColorSpaceModelAdapter()
        : ColorSpaceModelAdapter("PDLab", 3), IPDLab;

    private sealed class PdIndexedColorSpaceModelAdapter(IModelObject? baseColorSpace)
        : ColorSpaceModelAdapter("PDIndexed", 1), IPDIndexed
    {
        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            linkName == "base"
                ? baseColorSpace is null ? Array.Empty<IModelObject>() : [baseColorSpace]
                : base.GetLinkedObjects(linkName);
    }

    private sealed class PdSeparationColorSpaceModelAdapter(
        string? colorantName,
        IModelObject? alternate,
        IModelObject? tintTransform)
        : ColorSpaceModelAdapter("PDSeparation", 1), IPDSeparation
    {
        public string? Getname() => colorantName;
        public bool? GetareTintAndAlternateConsistent() => null;

        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            linkName switch
            {
                "alternate" => alternate is null ? Array.Empty<IModelObject>() : [alternate],
                "colorantName" => colorantName is null
                    ? Array.Empty<IModelObject>()
                    : [new CosUnicodeNameModelAdapter(System.Text.Encoding.Latin1.GetBytes(colorantName))],
                "tintTransform" => tintTransform is null
                    ? Array.Empty<IModelObject>()
                    : [tintTransform],
                _ => base.GetLinkedObjects(linkName)
            };
    }

    private sealed class PdDeviceNColorSpaceModelAdapter(
        long? components,
        IReadOnlyList<byte[]> colorantNames,
        IModelObject? alternate,
        IModelObject? tintTransform)
        : ColorSpaceModelAdapter("PDDeviceN", components), IPDDeviceN
    {
        public bool? GetareColorantsPresent() => null;

        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            linkName switch
            {
                "alternate" => alternate is null ? Array.Empty<IModelObject>() : [alternate],
                "colorantNames" => colorantNames
                    .Select(name => (IModelObject) new CosUnicodeNameModelAdapter(name))
                    .ToArray(),
                "tintTransform" => tintTransform is null
                    ? Array.Empty<IModelObject>()
                    : [tintTransform],
                _ => base.GetLinkedObjects(linkName)
            };
    }

    private class PdIccBasedColorSpaceModelAdapter(
        long? components,
        IICCInputProfile profile,
        string objectType = "PDICCBased")
        : ColorSpaceModelAdapter(objectType, components), IPDICCBased
    {
        public string? GetICCProfileIndirect() => profile is IccInputProfileModelAdapter input
            ? input.IndirectReference
            : null;

        public string? GetcurrentTransparencyProfileIndirect() => null;

        public string? GetICCProfileMD5() => profile is IccInputProfileModelAdapter input
            ? input.GetMd5()
            : null;

        public string? GetcurrentTransparencyICCProfileMD5() => null;

        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            linkName == "iccProfile" ? [profile] : base.GetLinkedObjects(linkName);
    }

    private sealed class PdIccBasedCmykColorSpaceModelAdapter(long? components, IICCInputProfile profile)
        : PdIccBasedColorSpaceModelAdapter(components, profile, "PDICCBasedCMYK"), IPDICCBasedCMYK
    {
        public long? GetOPM() => null;
        public bool? GetoverprintFlag() => null;
    }

    private sealed class PdPatternColorSpaceModelAdapter(long? components, IPDColorSpace? baseColorSpace)
        : ColorSpaceModelAdapter("PDPattern", components), IPDPattern
    {
        public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
            linkName == "base"
                ? baseColorSpace is null ? Array.Empty<IModelObject>() : [baseColorSpace]
                : base.GetLinkedObjects(linkName);
    }

    private sealed class IccInputProfileModelAdapter : GenericModelObject, IICCInputProfile
    {
        private readonly CosStream? _stream;
        private readonly CosDictionary? _dictionary;

        public IccInputProfileModelAdapter(
            CosStream? stream,
            CosDictionary? dictionary,
            CosValue profileValue) : base("ICCInputProfile")
        {
            _stream = stream;
            _dictionary = dictionary;
            IndirectReference = profileValue is CosIndirectReference reference
                ? $"{reference.ObjectNumber} {reference.Generation}"
                : null;
        }

        public string? IndirectReference { get; }

        public long? GetN() => _dictionary is not null &&
                               _dictionary.TryGetValue("N", out var value) &&
                               value is CosInteger integer
            ? integer.Value
            : null;

        public string? GetdeviceClass() => GetHeaderText(12);
        public string? GetcolorSpace() => GetHeaderText(16);

        public double? Getversion()
        {
            var data = _stream?.RawData;
            if (data is null || data.Length < 128 || !HasIccSignature(data))
                return null;
            return data[8] + data[9] / 100d;
        }

        public bool? GetisValid() => null;

        public string? GetMd5() => _stream is null
            ? null
            : Convert.ToHexString(System.Security.Cryptography.MD5.HashData(_stream.RawData))
                .ToLowerInvariant();

        private string? GetHeaderText(int offset)
        {
            var data = _stream?.RawData;
            return data is not null && data.Length >= 128 && HasIccSignature(data)
                ? System.Text.Encoding.ASCII.GetString(data, offset, 4)
                : null;
        }

        private static bool HasIccSignature(byte[] data) =>
            data.AsSpan(36, 4).SequenceEqual("acsp"u8);
    }

    private sealed class PdfFunctionModelAdapter(CosDictionary dictionary, long functionType)
        : GenericModelObject("PDFunction"), IPDFunction
    {
        public long? GetFunctionType() => functionType;
        public string? Getentries() => string.Join("&", dictionary.Entries.Keys);
        public string? GetobjectKey() => null;
    }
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

public class PdXImageModelAdapter : GenericModelObject, IPDXImage
{
    private readonly CosDictionary _image;
    private readonly PdfDocumentReader? _reader;
    private readonly bool _isStream;
    private readonly PdfResources? _resources;

    public PdXImageModelAdapter(
        CosDictionary image,
        PdfDocumentReader? reader = null,
        bool isStream = false,
        string objectType = "PDXImage",
        PdfResources? resources = null) : base(objectType)
    {
        _image = image;
        _reader = reader;
        _isStream = isStream;
        _resources = resources;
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
        value is CosInteger integer
            ? integer.Value
            : null;

    public bool? GetisMask()
    {
        if (!_image.TryGetValue("ImageMask", out var value))
            return false;
        return value is CosBoolean boolean ? boolean.Value : null;
    }

    public bool? GetisInherited() => null;

    public string? GetSubtype() =>
        _image.TryGetValue("Subtype", out var value) &&
        value is CosName name
            ? name.Text
            : "Image";

    public bool? GetcontainsOPI() => _image.TryGetValue("OPI", out _);
    public bool? GetcontainsSMask() => _image.TryGetValue("SMask", out _);
    public string? Getentries() => string.Join("&", _image.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName)
    {
        switch (linkName)
        {
            case "imageCS":
                return _image.TryGetValue("ColorSpace", out var colorSpace)
                    ? PdColorSpaceModelAdapter.CreateForParserValue(colorSpace, _reader, _resources) is { } model
                        ? [model]
                        : Array.Empty<IModelObject>()
                    : Array.Empty<IModelObject>();
            case "SMask":
            case "Mask":
                return GetMaskImage(linkName);
            case "Intent":
                return GetRenderingIntent();
            case "Alternates":
                return GetAlternateImages();
            case "jpxStream":
                return HasJpxDecodeFilter()
                    ? [new Jpeg2000ModelAdapter(_image)]
                    : Array.Empty<IModelObject>();
            default:
                return base.GetLinkedObjects(linkName);
        }
    }

    private IReadOnlyList<IModelObject> GetMaskImage(string linkName)
    {
        var key = linkName;
        if (_reader is null || !_image.TryGetValue(key, out var value))
            return Array.Empty<IModelObject>();

        var resolved = _reader.ResolveReference(value);
        var dictionary = resolved switch
        {
            CosStream stream => stream.Dictionary,
            CosDictionary directDictionary => directDictionary,
            _ => null
        };
        if (dictionary is null ||
            !dictionary.TryGetValue("Subtype", out var subtype) ||
            subtype is not CosName {Text: "Image"})
            return Array.Empty<IModelObject>();

        var isStream = resolved is CosStream;
        return key == "SMask"
            ? [new PdSoftMaskImageModelAdapter(dictionary, _reader, isStream)]
            : [new PdMaskImageModelAdapter(dictionary, _reader, isStream)];
    }

    private IReadOnlyList<IModelObject> GetRenderingIntent()
    {
        if (!_image.TryGetValue("Intent", out var value))
            return Array.Empty<IModelObject>();
        value = _reader?.ResolveReference(value) ?? value;
        return value is CosName name
            ? [new CosRenderingIntentModelAdapter(name.Text)]
            : Array.Empty<IModelObject>();
    }

    private IReadOnlyList<IModelObject> GetAlternateImages()
    {
        if (_reader is null ||
            !_image.TryGetValue("Alternates", out var value) ||
            _reader.ResolveReference(value) is not CosArray alternates)
            return Array.Empty<IModelObject>();

        var images = new List<IModelObject>();
        foreach (var alternateValue in alternates.Values)
        {
            if (_reader.ResolveDictionary(alternateValue) is not { } alternate ||
                !alternate.TryGetValue("Image", out var imageValue))
                continue;

            var image = _reader.ResolveReference(imageValue);
            if (image is not CosStream stream ||
                !stream.Dictionary.TryGetValue("Subtype", out var subtype) ||
                subtype is not CosName {Text: "Image"})
                continue;

            images.Add(new PdXImageModelAdapter(
                stream.Dictionary,
                _reader,
                true,
                resources: _resources));
        }

        return images.AsReadOnly();
    }

    private bool HasJpxDecodeFilter()
    {
        if (!_isStream || !_image.TryGetValue("Filter", out var value))
            return false;

        value = _reader?.ResolveReference(value) ?? value;
        return value switch
        {
            CosName name => name.Text == "JPXDecode",
            CosArray filters => filters.Values.Any(filter =>
                (_reader?.ResolveReference(filter) ?? filter) is CosName {Text: "JPXDecode"}),
            _ => false
        };
    }
}

public sealed class PdMaskImageModelAdapter : PdXImageModelAdapter, IPDMaskImage
{
    public PdMaskImageModelAdapter(CosDictionary image, PdfDocumentReader? reader, bool isStream)
        : base(image, reader, isStream, "PDMaskImage") { }
}

public sealed class PdSoftMaskImageModelAdapter : PdXImageModelAdapter, IPDSMaskImage
{
    public PdSoftMaskImageModelAdapter(CosDictionary image, PdfDocumentReader? reader, bool isStream)
        : base(image, reader, isStream, "PDSMaskImage") { }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "imageCS"
            ? Array.Empty<IModelObject>()
            : base.GetLinkedObjects(linkName);
}

internal sealed class CosRenderingIntentModelAdapter : GenericModelObject, ICosRenderingIntent
{
    private readonly string _name;

    public CosRenderingIntentModelAdapter(string name) : base("CosRenderingIntent")
    {
        _name = name;
    }

    public string? GetinternalRepresentation() => _name;
}

internal sealed class Jpeg2000ModelAdapter : GenericModelObject, IJPEG2000
{
    private readonly CosDictionary _image;

    public Jpeg2000ModelAdapter(CosDictionary image) : base("JPEG2000")
    {
        _image = image;
    }

    public long? GetnrColorChannels() => null;
    public long? GetnrColorSpaceSpecs() => null;
    public long? GetnrColorSpacesWithApproxField() => null;
    public long? GetcolrMethod() => null;
    public long? GetcolrEnumCS() => null;
    public long? GetbitDepth() => null;
    public bool? GetbpccBoxPresent() => null;
    public bool? GethasColorSpace() => _image.TryGetValue("ColorSpace", out _);
}

public sealed class PdXFormModelAdapter : GenericModelObject, IPDXForm
{
    private readonly CosDictionary _form;
    private readonly CosStream? _formStream;
    private readonly PdfDocument? _document;
    private readonly CosDictionary? _inheritedResources;
    private readonly bool _unresolvedAppearance;

    public PdXFormModelAdapter(CosDictionary form) : base("PDXForm")
    {
        _form = form;
    }

    internal PdXFormModelAdapter(CosDictionary form, CosStream? formStream, PdfDocument document)
        : this(form)
    {
        _formStream = formStream;
        _document = document;
    }

    internal PdXFormModelAdapter(
        CosDictionary form,
        CosStream? formStream,
        PdfDocument document,
        CosDictionary? inheritedResources,
        bool unresolvedAppearance = false)
        : this(form, formStream, document)
    {
        _inheritedResources = inheritedResources;
        _unresolvedAppearance = unresolvedAppearance;
    }

    internal CosDictionary Dictionary => _form;
    internal CosStream? Stream => _formStream;
    internal CosDictionary? InheritedResources => _inheritedResources;
    internal bool IsUnresolvedAppearance => _unresolvedAppearance;

    public string? GetSubtype2()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("Subtype2", out var value) &&
               value is CosName name
            ? name.Text
            : null;
    }

    public bool? GetcontainsPS()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("PS", out _);
    }
    public bool? GetcontainsRef()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("Ref", out _);
    }

    public bool? GetisUniqueSemanticParent()
    {
        EnsureAppearanceResolved();
        return _formStream is not null && _document is not null
            ? PdfFormXObjectSemantics.HasUniqueSemanticParent(
                _form,
                _formStream,
                _document,
                _inheritedResources)
            : null;
    }

    public bool? GethasConsistentParentTreeMcids()
    {
        EnsureAppearanceResolved();
        return _formStream is not null && _document is not null
            ? PdfPageStructureConsistency.HasConsistentParentTreeMcids(
                _formStream,
                _document,
                _inheritedResources)
            : null;
    }

    public bool? GetisInherited()
    {
        EnsureAppearanceResolved();
        return null;
    }

    public string? GetSubtype()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("Subtype", out var value) &&
               value is CosName name
            ? name.Text
            : "Form";
    }

    public bool? GetcontainsOPI()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("OPI", out _);
    }

    public bool? GetcontainsSMask()
    {
        EnsureAppearanceResolved();
        return _form.TryGetValue("SMask", out _);
    }

    public string? Getentries()
    {
        EnsureAppearanceResolved();
        return string.Join("&", _form.Entries.Keys);
    }

    public string? GetobjectKey()
    {
        EnsureAppearanceResolved();
        return null;
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName)
    {
        if (linkName != "contentStream" ||
            _formStream is null ||
            _document is null)
            return base.GetLinkedObjects(linkName);

        var resources = GetResourcesDictionary();
        var namedPropertyResources = resources is not null &&
                                     resources.TryGetValue("Properties", out var propertiesValue)
            ? _document.Reader.ResolveDictionary(propertiesValue)
            : null;
        return
        [
            new PdContentStreamModelAdapter(
                new PdfContentStream(_formStream),
                namedPropertyResources,
                _document.Reader,
                _document,
                resources)
        ];
    }

    internal CosDictionary? GetResourcesDictionary() =>
        _form.TryGetValue("Resources", out var resourcesValue)
            ? _document?.Reader.ResolveDictionary(resourcesValue)
            : _inheritedResources;

    private void EnsureAppearanceResolved()
    {
        if (_unresolvedAppearance)
            throw new NotSupportedException("An annotation appearance stream is malformed or unresolved.");
    }
}

public sealed class PdContentStreamModelAdapter : GenericModelObject, IPDContentStream
{
    private readonly PdfContentStream _stream;
    private readonly CosDictionary? _namedPropertyResources;
    private readonly PdfDocumentReader? _reader;
    private readonly PdfDocument? _document;
    private readonly CosDictionary? _resources;

    public PdContentStreamModelAdapter(
        PdfContentStream stream,
        CosDictionary? namedPropertyResources = null,
        PdfDocumentReader? reader = null,
        PdfDocument? document = null,
        CosDictionary? resources = null) : base("PDContentStream")
    {
        _stream = stream;
        _namedPropertyResources = namedPropertyResources;
        _reader = reader;
        _document = document;
        _resources = resources;
    }

    public static IPDContentStream FromParserValue(
        PdfContentStream stream,
        CosDictionary? namedPropertyResources = null,
        PdfDocumentReader? reader = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new PdContentStreamModelAdapter(stream, namedPropertyResources, reader);
    }

    public string? GetundefinedResourceNames() => null;
    public string? GetinheritedResourceNames() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "operators" => GetOperatorAdapters(),
            "inlineImages" => _stream.GetInlineImages()
                .Select(image => (IModelObject) new PdInlineImageModelAdapter(image))
                .ToArray(),
            "resources" when _document is not null && _resources is not null =>
                [new PdResourcesModelAdapter(new PdfResources(_resources), _document)],
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetOperatorAdapters()
    {
        var markedContent = new List<(bool? ActualText, bool? Alt)>();
        var result = new List<IModelObject>();
        foreach (var operatorData in _stream.GetOperators())
        {
            var actualTextPresent = GetActivePresence(markedContent, actualText: true);
            var altPresent = GetActivePresence(markedContent, actualText: false);
            var operatorAdapter = PdOperatorModelAdapter.FromParserValue(
                operatorData,
                _namedPropertyResources,
                _reader,
                actualTextPresent,
                altPresent);
            result.Add(operatorAdapter);

            if (operatorData.Name is "BMC" or "BDC")
            {
                markedContent.Add(operatorAdapter is PdOperatorModelAdapter markedOperator
                    ? markedOperator.GetMarkedContentPresence()
                    : (null, null));
            }
            else if (operatorData.Name == "EMC" && markedContent.Count > 0)
            {
                markedContent.RemoveAt(markedContent.Count - 1);
            }
        }

        return result.AsReadOnly();
    }

    private static bool? GetActivePresence(
        IReadOnlyList<(bool? ActualText, bool? Alt)> markedContent,
        bool actualText)
    {
        var unknown = false;
        foreach (var context in markedContent)
        {
            var present = actualText ? context.ActualText : context.Alt;
            if (present == true)
                return true;
            unknown |= present is null;
        }

        return unknown ? null : false;
    }

    public string? Getentries() => null;
    public string? GetobjectKey() => null;
}

public class PdOperatorModelAdapter : GenericModelObject
{
    private readonly VeraPdf.Parser.Pd.PdfContentOperator _operator;
    private readonly CosDictionary? _namedPropertyResources;
    private readonly PdfDocumentReader? _reader;
    private readonly bool? _actualTextPresent;
    private readonly bool? _altPresent;

    public PdOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources = null,
        PdfDocumentReader? reader = null,
        bool? actualTextPresent = null,
        bool? altPresent = null)
        : base(operatorData.Name switch
        {
            "Tj" => "Op_Tj",
            "Tf" => "Op_Tf",
            "BT" => "Op_BT",
            "ET" => "Op_ET",
            "'" => "Op_Quote",
            "\"" => "Op_DoubleQuote",
            "TJ" => "Op_TJ_Big",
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
        _namedPropertyResources = namedPropertyResources;
        _reader = reader;
        _actualTextPresent = actualTextPresent;
        _altPresent = altPresent;
    }

    public string? GetOperatorName() => _operator.Name;

    internal static IModelObject FromParserValue(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent = null,
        bool? altPresent = null) =>
        operatorData.Name switch
        {
            "BMC" => new PdBmcOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "BDC" => new PdBdcOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "EMC" => new PdEmcOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "'" => new PdQuoteOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "\"" => new PdDoubleQuoteOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "Tj" => new PdTjOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            "TJ" => new PdTjArrayOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent),
            _ => new PdOperatorModelAdapter(
                operatorData, namedPropertyResources, reader, actualTextPresent, altPresent)
        };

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

    internal (bool? ActualText, bool? Alt) GetMarkedContentPresence()
    {
        if (_operator.Name == "BMC")
            return (false, false);
        if (_operator.Name != "BDC" || GetPropertiesDictionary() is not { } properties)
            return (null, null);
        return (
            properties.TryGetValue("ActualText", out _),
            properties.TryGetValue("Alt", out _));
    }

    public string? GetTag() =>
        _operator.Name is "BMC" or "BDC" &&
        _operator.Operands.FirstOrDefault() is {Type: PdfTokenType.Name, Text: { } tag}
            ? tag
            : null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "tag" => GetTagObject(),
            "properties" => GetPropertiesObject(),
            "Lang" => GetLanguageObject(),
            "actualText" => GetMarkedContentStringObject("ActualText"),
            "alt" => GetMarkedContentStringObject("Alt"),
            "showString" => GetShowStringObject(),
            "specialStrings" => GetSpecialStrings(),
            "usedGlyphs" => GetGlyphs(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetMarkedContentStringObject(string propertyName)
    {
        if (_operator.Name is not ("BMC" or "BDC") ||
            GetPropertiesDictionary() is not { } properties ||
            !properties.TryGetValue(propertyName, out var rawValue))
        {
            return Array.Empty<IModelObject>();
        }

        var value = _reader?.ResolveReference(rawValue) ?? rawValue;
        IModelObject? result = propertyName switch
        {
            "ActualText" => CosActualTextModelAdapter.FromParserValue(value),
            "Alt" => CosAltModelAdapter.FromParserValue(value),
            _ => null
        };
        return result is null ? Array.Empty<IModelObject>() : [result];
    }

    private IReadOnlyList<IModelObject> GetLanguageObject()
    {
        var properties = GetPropertiesDictionary();
        if (_operator.Name != "BDC" ||
            properties is null ||
            !properties.TryGetValue("Lang", out var rawValue))
        {
            return Array.Empty<IModelObject>();
        }

        var value = _reader?.ResolveReference(rawValue) ?? rawValue;
        var language = CosLangModelAdapter.FromParserValue(value);
        return language is null ? Array.Empty<IModelObject>() : [language];
    }

    private IReadOnlyList<IModelObject> GetPropertiesObject()
    {
        var properties = GetPropertiesDictionary();
        if (_operator.Name != "BDC" || properties is null)
        {
            return Array.Empty<IModelObject>();
        }

        return [CosDictionaryModelAdapter.FromParserValue(properties, _reader)];
    }

    private CosDictionary? GetPropertiesDictionary()
    {
        if (_operator.Name != "BDC")
            return null;

        var operand = _operator.Operands.Skip(1).FirstOrDefault();
        if (operand?.Value is CosDictionary directProperties)
            return directProperties;
        if (operand is not {Type: PdfTokenType.Name, Text: { } resourceName} ||
            _namedPropertyResources is null ||
            !_namedPropertyResources.TryGetValue(resourceName, out var resourceValue))
        {
            return null;
        }

        return _reader?.ResolveDictionary(resourceValue) ?? resourceValue as CosDictionary;
    }

    private IReadOnlyList<IModelObject> GetTagObject()
    {
        var operand = _operator.Operands.FirstOrDefault();
        if (_operator.Name is not ("BMC" or "BDC") ||
            operand?.Type != PdfTokenType.Name ||
            operand.Text is not { } tag)
        {
            return Array.Empty<IModelObject>();
        }

        return [CosNameModelAdapter.FromInternalRepresentation(tag)];
    }

    private IReadOnlyList<IModelObject> GetGlyphs()
    {
        var result = new List<IModelObject>();
        foreach (var character in GetShownText().EnumerateRunes())
        {
            result.Add(new PdGlyphModelAdapter(
                null,
                null,
                null,
                null,
                null,
                character.ToString(),
                _actualTextPresent,
                _altPresent));
        }

        return result.AsReadOnly();
    }

    private IReadOnlyList<IModelObject> GetSpecialStrings()
    {
        if (_operator.Name != "TJ" ||
            _operator.Operands.FirstOrDefault()?.Value is not CosArray array)
        {
            return Array.Empty<IModelObject>();
        }

        return [CosArrayModelAdapter.FromParserValue(array, _reader)];
    }

    private IReadOnlyList<IModelObject> GetShowStringObject()
    {
        if (_operator.Name != "Tj" ||
            _operator.Operands.FirstOrDefault()?.Value is not CosString value)
        {
            return Array.Empty<IModelObject>();
        }

        var result = CosStringModelAdapter.FromParserValue(value);
        return result is null ? Array.Empty<IModelObject>() : [result];
    }

    private string GetShownText()
    {
        var textOperand = _operator.Name switch
        {
            "Tj" or "'" => _operator.Operands.FirstOrDefault(),
            "\"" when _operator.Operands.Count >= 3 => _operator.Operands[2],
            _ => null
        };
        if (textOperand is {Type: PdfTokenType.LiteralString or PdfTokenType.HexString})
            return textOperand.Text ?? string.Empty;

        if (_operator.Name != "TJ" ||
            _operator.Operands.FirstOrDefault()?.Value is not CosArray array)
        {
            return string.Empty;
        }

        return string.Concat(array.Values
            .OfType<CosString>()
            .Select(value => value.Text));
    }
}

internal sealed class PdBmcOperatorModelAdapter : PdOperatorModelAdapter, IOp_BMC
{
    public PdBmcOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdBdcOperatorModelAdapter : PdOperatorModelAdapter, IOp_BDC
{
    public PdBdcOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdEmcOperatorModelAdapter : PdOperatorModelAdapter, IOp_EMC
{
    public PdEmcOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdTjArrayOperatorModelAdapter : PdOperatorModelAdapter, IOp_TJ_Big
{
    public PdTjArrayOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdTjOperatorModelAdapter : PdOperatorModelAdapter, IOp_Tj
{
    public PdTjOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdQuoteOperatorModelAdapter : PdOperatorModelAdapter, IOp_Quote
{
    public PdQuoteOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

internal sealed class PdDoubleQuoteOperatorModelAdapter : PdOperatorModelAdapter, IOp_DoubleQuote
{
    public PdDoubleQuoteOperatorModelAdapter(
        VeraPdf.Parser.Pd.PdfContentOperator operatorData,
        CosDictionary? namedPropertyResources,
        PdfDocumentReader? reader,
        bool? actualTextPresent,
        bool? altPresent)
        : base(operatorData, namedPropertyResources, reader, actualTextPresent, altPresent) { }
}

public sealed class PdGlyphModelAdapter : GenericModelObject, IGlyph
{
    private readonly string? _name;
    private readonly double? _widthFromDictionary;
    private readonly double? _widthFromFontProgram;
    private readonly bool? _isGlyphPresent;
    private readonly string? _toUnicode;
    private readonly long? _renderingMode;
    private readonly bool? _actualTextPresent;
    private readonly bool? _altPresent;

    public PdGlyphModelAdapter(
        string? name,
        double? widthFromDictionary,
        double? widthFromFontProgram,
        bool? isGlyphPresent,
        long? renderingMode,
        string? toUnicode,
        bool? actualTextPresent = null,
        bool? altPresent = null) : base("Glyph")
    {
        _name = name;
        _widthFromDictionary = widthFromDictionary;
        _widthFromFontProgram = widthFromFontProgram;
        _isGlyphPresent = isGlyphPresent;
        _renderingMode = renderingMode;
        _toUnicode = toUnicode;
        _actualTextPresent = actualTextPresent;
        _altPresent = altPresent;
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

    public bool? GetactualTextPresent() => _actualTextPresent;
    public bool? GetaltPresent() => _altPresent;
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

public class PdAnnotModelAdapter : GenericModelObject, IPDAnnot
{
    protected readonly PdfAnnotation Annotation;
    protected readonly PdfDocument? Document;
    private readonly CosDictionary? _structureParent;
    private readonly PdfPage? _page;
    protected CosDictionary? StructureParent => _structureParent;

    protected PdAnnotModelAdapter(
        PdfAnnotation annotation,
        PdfDocument? document,
        string objectType = "PDAnnot") : base(objectType)
    {
        Annotation = annotation;
        Document = document;
        _structureParent = document is null
            ? null
            : PdfStructureAssociations.GetParentElement(annotation, document);
        _page = document is null
            ? null
            : document.Pages.FirstOrDefault(page => page.GetAnnotations(document)
                .Any(candidate => ReferenceEquals(candidate.Dictionary, annotation.Dictionary)));
    }

    public static IPDAnnot FromParserValue(PdfAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return (IPDAnnot) CreateForParserValue(annotation, null);
    }

    public static IModelObject CreateForParserValue(PdfAnnotation annotation, PdfDocument? document)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return annotation.GetName("Subtype") switch
        {
            "Link" => new PdLinkAnnotModelAdapter(annotation, document),
            "Widget" => new PdWidgetAnnotModelAdapter(annotation, document),
            "FileAttachment" => new PdFileAttachmentAnnotModelAdapter(annotation, document),
            "Ink" => new PdInkAnnotModelAdapter(annotation, document),
            "RubberStamp" => new PdRubberStampAnnotModelAdapter(annotation, document),
            "3D" => new Pd3DAnnotModelAdapter(annotation, document),
            "Movie" => new PdMovieAnnotModelAdapter(annotation, document),
            "Popup" => new PdPopupAnnotModelAdapter(annotation, document),
            "PrinterMark" => new PdPrinterMarkAnnotModelAdapter(annotation, document),
            "RichMedia" => new PdRichMediaAnnotModelAdapter(annotation, document),
            "Screen" => new PdScreenAnnotModelAdapter(annotation, document),
            "Sound" => new PdSoundAnnotModelAdapter(annotation, document),
            "TrapNet" => new PdTrapNetAnnotModelAdapter(annotation, document),
            "Watermark" => new PdWatermarkAnnotModelAdapter(annotation, document),
            "Text" or "FreeText" or "Line" or "Square" or "Circle" or "Polygon" or
                "PolyLine" or "Highlight" or "Underline" or "Squiggly" or "StrikeOut" or
                "Stamp" or "Caret" => new PdMarkupAnnotModelAdapter(annotation, document),
            _ => new PdAnnotModelAdapter(annotation, document)
        };
    }

    public string? GetSubtype() => Annotation.GetName("Subtype");
    public double? GetCA() => Annotation.GetReal("CA");
    public long? GetF() => Annotation.GetInteger("F") ?? 0;

    public string? GetAP()
    {
        if (!Annotation.Dictionary.TryGetValue("AP", out var value) || Document is null)
            return null;
        var appearance = Document.Reader.ResolveDictionary(value);
        return appearance is null ? null : string.Join("&", appearance.Entries.Keys);
    }

    public bool? GetcontainsAppearances()
    {
        if (!Annotation.Dictionary.TryGetValue("AP", out var value))
            return false;
        return Document is null
            ? value is CosDictionary
            : Document.Reader.ResolveDictionary(value) is not null;
    }

    public string? GetFT() => Annotation.GetName("FT");

    public string? GetN_type()
    {
        if (!Annotation.Dictionary.TryGetValue("AP", out var value))
            return null;
        var appearance = Document is null
            ? value as CosDictionary
            : Document.Reader.ResolveDictionary(value);
        if (appearance is null || !appearance.TryGetValue("N", out var normal))
            return null;
        var resolved = Document is null ? normal : Document.Reader.ResolveReference(normal);
        return resolved switch
        {
            CosStream => "stream",
            CosDictionary => "dictionary",
            _ => null
        };
    }

    public bool? GetcontainsC() => Annotation.Dictionary.TryGetValue("C", out _);
    public bool? GetcontainsIC() => Annotation.Dictionary.TryGetValue("IC", out _);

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

    public bool? GetcontainsA() => Annotation.Dictionary.TryGetValue("A", out _);
    public bool? GetcontainsAA() => Annotation.Dictionary.TryGetValue("AA", out _);

    public string? GetstructParentType() => Document is null
        ? null
        : PdfStructureAssociations.GetStructureType(_structureParent, Document);

    public string? GetstructParentStandardType() => Document is null
        ? null
        : PdfStructureAssociations.GetStandardStructureType(_structureParent, Document);

    public string? GetstructParentObjectKey() => Document is null || _structureParent is null
        ? null
        : PdfStructureAssociations.GetObjectKey(_structureParent, Document);

    public bool? GetcontainsLang() => Annotation.Dictionary.TryGetValue("Lang", out _);

    public string? GetContents() => Annotation.Get("Contents") is CosString value
        ? value.Text
        : null;

    public string? GetAlt() => Document is null
        ? null
        : PdfStructureAssociations.GetAlternateText(_structureParent, Document);

    public bool? GethasMatchingObjectReference()
    {
        if (Document is null)
            return null;
        return PdfStructureAssociations.HasMatchingObjectReference(Annotation, _structureParent, Document) ??
               throw new NotSupportedException("Annotation structure association evidence is incomplete.");
    }

    public bool? GetisOutsideCropBox()
    {
        if (Document is null || _page is null || ReadRect() is not { } rectangle ||
            _page.GetCropBox(Document) is not {Length: >= 4} cropBox ||
            cropBox.Any(component => !double.IsFinite(component)))
            return null;

        var left = Math.Min(rectangle[0], rectangle[2]);
        var right = Math.Max(rectangle[0], rectangle[2]);
        var bottom = Math.Min(rectangle[1], rectangle[3]);
        var top = Math.Max(rectangle[1], rectangle[3]);
        var cropLeft = Math.Min(cropBox[0], cropBox[2]);
        var cropRight = Math.Max(cropBox[0], cropBox[2]);
        var cropBottom = Math.Min(cropBox[1], cropBox[3]);
        var cropTop = Math.Max(cropBox[1], cropBox[3]);
        return right <= cropLeft || left >= cropRight || top <= cropBottom || bottom >= cropTop;
    }

    public bool? GetisArtifact()
    {
        if (Document is null)
            return null;
        if (!Annotation.Dictionary.TryGetValue("StructParent", out _))
            return false;
        if (Annotation.GetInteger("StructParent") is null || _structureParent is null)
            return null;
        return PdfStructureAssociations.IsContainedInArtifact(_structureParent, Document);
    }

    private double[]? ReadRect()
    {
        if (Document is null || !Annotation.Dictionary.TryGetValue("Rect", out var value))
            return null;
        var rect = Document.Reader.ResolveReference(value) as CosArray;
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
            if (!double.IsFinite(result[index]))
                return null;
        }

        return result;
    }

    public string? Getentries() => string.Join("&", Annotation.Dictionary.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "A" => Document is not null &&
                   Annotation.Dictionary.TryGetValue("A", out var actionValue) &&
                   Document.Reader.ResolveDictionary(actionValue) is { } action
                ? [PdActionModelAdapter.FromParserValue(action, Document.Reader)]
                : Array.Empty<IModelObject>(),
            "AA" => Document is not null &&
                    Annotation.Dictionary.TryGetValue("AA", out var additionalActionsValue) &&
                    Document.Reader.ResolveDictionary(additionalActionsValue) is { } additionalActions
                ? [new PdAdditionalActionsModelAdapter(additionalActions, Document.Reader, null)]
                : Array.Empty<IModelObject>(),
            "appearance" => GetAppearanceForms(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetAppearanceForms()
    {
        if (Document is null || !Annotation.Dictionary.TryGetValue("AP", out var appearanceValue))
            return Array.Empty<IModelObject>();

        var inheritedResources = _page?.GetResources(Document)?.Dictionary;
        var result = new List<IModelObject>();
        CosDictionary? appearances;
        try
        {
            appearances = Document.Reader.ResolveDictionary(appearanceValue);
        }
        catch (Exception exception) when (
            exception is IOException or ArgumentException or FormatException)
        {
            return [CreateUnresolvedAppearance()];
        }

        if (appearances is null)
            return [CreateUnresolvedAppearance()];

        foreach (var key in new[] {"N", "D", "R"})
        {
            if (!appearances.TryGetValue(key, out var value))
                continue;

            try
            {
                var resolved = Document.Reader.ResolveReference(value);
                if (resolved is CosStream stream)
                {
                    AddForm(stream);
                    continue;
                }

                if (resolved is CosDictionary states)
                {
                    foreach (var stateValue in states.Entries.Values)
                    {
                        if (Document.Reader.ResolveReference(stateValue) is CosStream stateStream)
                            AddForm(stateStream);
                        else
                            result.Add(CreateUnresolvedAppearance());
                    }

                    continue;
                }

                result.Add(CreateUnresolvedAppearance());
            }
            catch (Exception exception) when (
                exception is IOException or ArgumentException or FormatException)
            {
                result.Add(CreateUnresolvedAppearance());
            }
        }

        return result.AsReadOnly();

        void AddForm(CosStream stream)
        {
            if (stream.Dictionary.TryGetValue("Subtype", out var subtypeValue) &&
                Document.Reader.ResolveReference(subtypeValue) is CosName {Text: "Form"})
            {
                result.Add(new PdXFormModelAdapter(
                    stream.Dictionary,
                    stream,
                    Document,
                    inheritedResources));
                return;
            }

            result.Add(CreateUnresolvedAppearance());
        }

        PdXFormModelAdapter CreateUnresolvedAppearance() =>
            new(
                Annotation.Dictionary,
                null,
                Document,
                inheritedResources,
                unresolvedAppearance: true);
    }
}

public class PdActionModelAdapter : GenericModelObject, IPDAction
{
    private readonly CosDictionary _action;
    private readonly PdfDocumentReader _reader;
    private readonly HashSet<CosDictionary> _ancestors;

    protected PdActionModelAdapter(
        CosDictionary action,
        PdfDocumentReader reader,
        string objectType,
        HashSet<CosDictionary> ancestors) : base(objectType)
    {
        _action = action;
        _reader = reader;
        _ancestors = ancestors;
    }

    internal CosDictionary Dictionary => _action;
    protected PdfDocumentReader Reader => _reader;

    public static PdActionModelAdapter FromParserValue(
        CosDictionary action,
        PdfDocumentReader reader,
        HashSet<CosDictionary>? ancestors = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(reader);
        var path = ancestors is null
            ? new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance)
            : new HashSet<CosDictionary>(ancestors, ReferenceEqualityComparer.Instance);
        path.Add(action);
        var subtype = ReadName(action, "S", reader);
        return subtype switch
        {
            "GoTo" => new PdGoToActionModelAdapter(action, reader, path),
            "Named" => new PdNamedActionModelAdapter(action, reader, path),
            _ => new PdActionModelAdapter(action, reader, "PDAction", path)
        };
    }

    public string? GetS() => ReadName(_action, "S", _reader);
    public string? Getentries() => string.Join("&", _action.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName)
    {
        if (linkName != "Next" || !_action.TryGetValue("Next", out var nextValue))
            return linkName == "Next" ? Array.Empty<IModelObject>() : base.GetLinkedObjects(linkName);

        var next = _reader.ResolveReference(nextValue);
        if (next is CosDictionary dictionary)
            return CreateNext(dictionary);
        if (next is not CosArray array)
            return Array.Empty<IModelObject>();

        var result = new List<IModelObject>();
        foreach (var item in array.Values)
            if (_reader.ResolveDictionary(item) is { } child)
                result.AddRange(CreateNext(child));
        return result.AsReadOnly();
    }

    private IReadOnlyList<IModelObject> CreateNext(CosDictionary dictionary) =>
        _ancestors.Contains(dictionary)
            ? Array.Empty<IModelObject>()
            : [FromParserValue(dictionary, _reader, _ancestors)];

    private static string? ReadName(CosDictionary dictionary, string key, PdfDocumentReader reader) =>
        dictionary.TryGetValue(key, out var value) &&
        reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
}

internal sealed class PdGoToActionModelAdapter : PdActionModelAdapter, IPDGoToAction
{
    public PdGoToActionModelAdapter(
        CosDictionary action,
        PdfDocumentReader reader,
        HashSet<CosDictionary> ancestors)
        : base(action, reader, "PDGoToAction", ancestors) { }

    public bool? GetcontainsStructDestination()
    {
        var destination = Dictionary.TryGetValue("SD", out var structureDestination)
            ? structureDestination
            : Dictionary.TryGetValue("D", out var regularDestination)
                ? regularDestination
                : null;
        if (destination is null)
            return null;

        var resolved = Reader.ResolveReference(destination) ?? destination;
        return new PdDestinationModelAdapter(resolved, Reader).GetisStructDestination();
    }
}

internal sealed class PdNamedActionModelAdapter : PdActionModelAdapter, IPDNamedAction
{
    private readonly CosDictionary _action;
    private readonly PdfDocumentReader _reader;

    public PdNamedActionModelAdapter(
        CosDictionary action,
        PdfDocumentReader reader,
        HashSet<CosDictionary> ancestors)
        : base(action, reader, "PDNamedAction", ancestors)
    {
        _action = action;
        _reader = reader;
    }

    public string? GetN() => _action.TryGetValue("N", out var value) &&
                             _reader.ResolveReference(value) is CosName name
        ? name.Text
        : null;
}

internal sealed class PdAdditionalActionsModelAdapter : GenericModelObject, IPDAdditionalActions
{
    private readonly CosDictionary _additionalActions;
    private readonly PdfDocumentReader _reader;
    private readonly string? _parentType;

    public PdAdditionalActionsModelAdapter(
        CosDictionary additionalActions,
        PdfDocumentReader reader,
        string? parentType) : base("PDAdditionalActions")
    {
        _additionalActions = additionalActions;
        _reader = reader;
        _parentType = parentType;
    }

    public string? GetparentType() => _parentType;
    public string? Getentries() => string.Join("&", _additionalActions.Entries.Keys);
    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "Actions"
            ? _additionalActions.Entries.Values
                .Where(value => value is not null)
                .Select(value => _reader.ResolveDictionary(value!))
                .Where(action => action is not null)
                .Select(action => (IModelObject) PdActionModelAdapter.FromParserValue(action!, _reader))
                .ToArray()
            : base.GetLinkedObjects(linkName);
}

public class PdMarkupAnnotModelAdapter : PdAnnotModelAdapter, IPDMarkupAnnot
{
    public PdMarkupAnnotModelAdapter(
        PdfAnnotation annotation,
        PdfDocument? document,
        string objectType = "PDMarkupAnnot") : base(annotation, document, objectType) { }

    public string? GetRC() => Annotation.Get("RC") is CosString value ? value.Text : null;
    public bool? GetcontainsRC() => Annotation.Dictionary.TryGetValue("RC", out _);
}

public sealed class PdFileAttachmentAnnotModelAdapter : PdMarkupAnnotModelAdapter, IPDFileAttachmentAnnot
{
    public PdFileAttachmentAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDFileAttachmentAnnot") { }

    public bool? GetcontainsFS() => Annotation.Dictionary.TryGetValue("FS", out _);

    public string? GetAFRelationship()
    {
        if (!Annotation.Dictionary.TryGetValue("FS", out var value))
            return null;
        var fileSpecification = Document is null
            ? value as CosDictionary
            : Document.Reader.ResolveDictionary(value);
        if (fileSpecification is null)
            throw new NotSupportedException("The file attachment annotation's file specification cannot be resolved.");
        if (!fileSpecification.TryGetValue("AFRelationship", out var relationship))
            return null;
        var resolvedRelationship = Document is null
            ? relationship
            : Document.Reader.ResolveReference(relationship);
        return resolvedRelationship is CosName name
            ? name.Text
            : throw new NotSupportedException("The file specification's AFRelationship is not a name.");
    }
}

public sealed class PdInkAnnotModelAdapter : PdMarkupAnnotModelAdapter, IPDInkAnnot
{
    public PdInkAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDInkAnnot") { }
}

public sealed class PdRubberStampAnnotModelAdapter : PdMarkupAnnotModelAdapter, IPDRubberStampAnnot
{
    public PdRubberStampAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDRubberStampAnnot") { }

    public string? GetName() => Annotation.GetName("Name");
}

public sealed class PdWidgetAnnotModelAdapter : PdAnnotModelAdapter, IPDWidgetAnnot
{
    public PdWidgetAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDWidgetAnnot") { }

    public string? GetTU() => FindFieldValue("TU") is CosString value ? value.Text : null;
    public bool? GetcontainsLbl() => null;

    public bool? GetisFieldWidget()
    {
        if (Document is null)
            return null;
        var dictionary = Annotation.Dictionary;
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        while (visited.Add(dictionary))
        {
            if (dictionary.TryGetValue("FT", out _))
                return true;
            if (!dictionary.TryGetValue("Parent", out var parentValue) ||
                Document.Reader.ResolveDictionary(parentValue) is not { } parent)
                return false;
            dictionary = parent;
        }

        return null;
    }

    private CosValue? FindFieldValue(string key)
    {
        var dictionary = Annotation.Dictionary;
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        while (visited.Add(dictionary))
        {
            if (dictionary.TryGetValue(key, out var value))
                return Document is null ? value : Document.Reader.ResolveReference(value);
            if (Document is null ||
                !dictionary.TryGetValue("Parent", out var parentValue) ||
                Document.Reader.ResolveDictionary(parentValue) is not { } parent)
                return null;
            dictionary = parent;
        }

        return null;
    }
}

public sealed class PdLinkAnnotModelAdapter : PdAnnotModelAdapter, IPDLinkAnnot
{
    private readonly PdfDocument? _document;
    private bool _searchedForDifferentTarget;
    private PdfAnnotation? _differentTargetAnnotation;

    public PdLinkAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDLinkAnnot")
    {
        _document = document;
    }

    public string? GetstructDestinationKey() =>
        _document is null ? null : GetDestinationTargetKey(Annotation);

    public string? GetdifferentTargetAnnotObjectKey()
    {
        var differentTarget = FindDifferentTargetAnnotation();
        if (differentTarget is null || _document is null)
            return null;
        return PdfStructureAssociations.GetObjectKey(differentTarget.Dictionary, _document.Reader) ??
               throw new NotSupportedException("A link annotation target has no indirect object key.");
    }

    public string? GetdifferentTargetAnnotDestinationKey() =>
        FindDifferentTargetAnnotation() is { } differentTarget
            ? GetDestinationTargetKey(differentTarget)
            : null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "Dest"
            ? GetDestination()
            : base.GetLinkedObjects(linkName);

    private IReadOnlyList<IModelObject> GetDestination()
    {
        if (_document is null)
            return Array.Empty<IModelObject>();

        var destination = GetDestinationValue(Annotation);
        return destination is null
            ? Array.Empty<IModelObject>()
            : [new PdDestinationModelAdapter(destination, _document.Reader)];
    }

    private string? GetDestinationTargetKey(PdfAnnotation annotation)
    {
        var destination = GetDestinationValue(annotation);
        if (destination is null)
            return null;
        if (destination is not CosArray {Values.Count: > 0} array ||
            _document is null ||
            _document.Reader.ResolveDictionary(array.Values[0]) is not { } target)
            throw new NotSupportedException("A link destination target could not be resolved.");

        var objectKey = array.Values[0] is CosIndirectReference targetReference
            ? $"{targetReference.ObjectNumber} {targetReference.Generation} R"
            : PdfStructureAssociations.GetObjectKey(target, _document.Reader);
        if (objectKey is null)
            throw new NotSupportedException("A link destination target could not be resolved.");
        return objectKey;
    }

    private CosValue? GetDestinationValue(PdfAnnotation annotation)
    {
        if (_document is null)
            return null;
        if (annotation.Dictionary.TryGetValue("Dest", out var destination))
            return _document.Reader.ResolveReference(destination) ?? destination;
        if (!annotation.Dictionary.TryGetValue("A", out var actionValue) ||
            _document.Reader.ResolveDictionary(actionValue) is not { } action ||
            ReadActionName(action, "S") != "GoTo")
            return null;

        if (action.TryGetValue("SD", out destination))
            return _document.Reader.ResolveReference(destination) ?? destination;
        if (!action.TryGetValue("D", out destination))
            return null;
        return _document.Reader.ResolveReference(destination) ?? destination;
    }

    private PdfAnnotation? FindDifferentTargetAnnotation()
    {
        if (_searchedForDifferentTarget)
            return _differentTargetAnnotation;
        _searchedForDifferentTarget = true;

        if (_document is null ||
            StructureParent is null ||
            GetDestinationTargetKey(Annotation) is not { } currentTarget)
            return null;

        foreach (var page in _document.Pages)
        foreach (var candidate in page.GetAnnotations(_document))
        {
            if (ReferenceEquals(candidate.Dictionary, Annotation.Dictionary) ||
                candidate.GetName("Subtype") != "Link" ||
                !ReferenceEquals(
                    PdfStructureAssociations.GetParentElement(candidate, _document),
                    StructureParent))
                continue;

            var candidateTarget = GetDestinationTargetKey(candidate);
            if (candidateTarget is not null &&
                !string.Equals(currentTarget, candidateTarget, StringComparison.Ordinal))
            {
                _differentTargetAnnotation = candidate;
                return _differentTargetAnnotation;
            }
        }

        return _differentTargetAnnotation;
    }

    private string? ReadActionName(CosDictionary action, string key) =>
        action.TryGetValue(key, out var value) &&
        _document!.Reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
}

public sealed class Pd3DAnnotModelAdapter : PdAnnotModelAdapter, IPD3DAnnot
{
    public Pd3DAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PD3DAnnot") { }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "stream3D" && Document is not null &&
        Annotation.Dictionary.TryGetValue("3DD", out var value) &&
        Document.Reader.ResolveDictionary(value) is { } stream
            ? [new Pd3DStreamModelAdapter(stream, Document.Reader)]
            : base.GetLinkedObjects(linkName);
}

public sealed class PdMovieAnnotModelAdapter : PdAnnotModelAdapter, IPDMovieAnnot
{
    public PdMovieAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDMovieAnnot") { }
}

public sealed class PdPopupAnnotModelAdapter : PdAnnotModelAdapter, IPDPopupAnnot
{
    public PdPopupAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDPopupAnnot") { }
}

public sealed class PdPrinterMarkAnnotModelAdapter : PdAnnotModelAdapter, IPDPrinterMarkAnnot
{
    public PdPrinterMarkAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDPrinterMarkAnnot") { }
}

public sealed class PdRichMediaAnnotModelAdapter : PdAnnotModelAdapter, IPDRichMediaAnnot
{
    public PdRichMediaAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDRichMediaAnnot") { }
}

public sealed class PdScreenAnnotModelAdapter : PdAnnotModelAdapter, IPDScreenAnnot
{
    public PdScreenAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDScreenAnnot") { }
}

public sealed class PdSoundAnnotModelAdapter : PdAnnotModelAdapter, IPDSoundAnnot
{
    public PdSoundAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDSoundAnnot") { }
}

public sealed class PdTrapNetAnnotModelAdapter : PdAnnotModelAdapter, IPDTrapNetAnnot
{
    public PdTrapNetAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDTrapNetAnnot") { }
}

public sealed class PdWatermarkAnnotModelAdapter : PdAnnotModelAdapter, IPDWatermarkAnnot
{
    public PdWatermarkAnnotModelAdapter(PdfAnnotation annotation, PdfDocument? document)
        : base(annotation, document, "PDWatermarkAnnot") { }
}

public sealed class PdDestinationModelAdapter : GenericModelObject, IPDDestination
{
    private readonly CosValue _destination;
    private readonly PdfDocumentReader _reader;

    public PdDestinationModelAdapter(CosValue destination, PdfDocumentReader reader)
        : base("PDDestination")
    {
        _destination = destination;
        _reader = reader;
    }

    public bool? GetisStructDestination()
    {
        if (_destination is not CosArray {Values.Count: >= 2} destination)
            return false;

        var targetValue = destination.Values[0];
        var target = _reader.ResolveDictionary(targetValue);
        if (target is null)
        {
            if (targetValue is CosIndirectReference)
                throw new NotSupportedException("The structure destination target could not be resolved.");
            return false;
        }

        if (!target.TryGetValue("S", out var structureType))
        {
            if (target.TryGetValue("Type", out var typeValue) &&
                _reader.ResolveReference(typeValue) is CosName {Text: "StructElem"})
                throw new NotSupportedException("The structure destination target has no structure type.");
            return false;
        }

        return _reader.ResolveReference(structureType) is CosName
            ? true
            : throw new NotSupportedException("The structure destination target has an invalid structure type.");
    }

    public string? Getentries() => _destination switch
    {
        CosArray array => $"[{array.Values.Count}]",
        CosName name => name.Text,
        _ => null
    };

    public string? GetobjectKey() => null;
}

public class PdFontModelAdapter : GenericModelObject, IPDFont
{
    private readonly PdfFont _font;
    private readonly PdfDocument _document;

    protected PdFontModelAdapter(PdfFont font, PdfDocument document, string objectType)
        : base(objectType)
    {
        _font = font;
        _document = document;
    }

    public static IModelObject FromParserValue(PdfFont font, PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(document);
        return font.Subtype switch
        {
            "Type1" => new PdType1FontModelAdapter(font, document),
            "TrueType" => new PdTrueTypeFontModelAdapter(font, document),
            "Type3" => new PdType3FontModelAdapter(font, document),
            "Type0" => new PdType0FontModelAdapter(font, document),
            "CIDFontType0" or "CIDFontType2" => new PdCidFontModelAdapter(font, document),
            _ => new PdFontModelAdapter(font, document, "PDFont")
        };
    }

    protected PdfFont Font => _font;
    protected PdfDocument Document => _document;

    public new string? GetType() => _font.Dictionary.TryGetValue("Type", out var value) &&
                                    value is CosName name
        ? name.Text
        : null;

    public bool? GetisInherited() => null;
    public string? GetSubtype() => _font.Subtype;

    public string? GetfontName()
    {
        if (_font.BaseFont is { } baseFont)
            return baseFont;
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return null;
        return _document.Reader.ResolveDictionary(descriptor)?.TryGetValue("FontName", out var value) == true &&
               _document.Reader.ResolveReference(value) is CosName fontName
            ? fontName.Text
            : null;
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "BaseFont" => GetBaseFont(),
            "fontFile" => GetFontFile(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetBaseFont() =>
        _font.Dictionary.TryGetValue("BaseFont", out var value) &&
        value is CosName name
            ? [new CosUnicodeNameModelAdapter(name.Name)]
            : Array.Empty<IModelObject>();

    private IReadOnlyList<IModelObject> GetFontFile()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return Array.Empty<IModelObject>();
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        if (dictionary is null)
            return Array.Empty<IModelObject>();
        foreach (var key in new[] {"FontFile", "FontFile2", "FontFile3"})
        {
            if (dictionary.TryGetValue(key, out var value) &&
                _document.Reader.ResolveReference(value) is CosStream)
            {
                return [new FontProgramModelAdapter()];
            }
        }

        return Array.Empty<IModelObject>();
    }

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
        if (dictionary is null)
            return null;
        var keys = new[] {"FontFile", "FontFile2", "FontFile3"};
        if (!keys.Any(dictionary.Entries.ContainsKey))
            return false;
        foreach (var key in keys)
        {
            if (!dictionary.TryGetValue(key, out var value))
                continue;
            return _document.Reader.ResolveReference(value) is CosStream;
        }

        return null;
    }

    public string? GetfontFileSubtype()
    {
        if (!_font.Dictionary.TryGetValue("FontDescriptor", out var descriptor))
            return null;
        var dictionary = _document.Reader.ResolveDictionary(descriptor);
        if (dictionary is null)
            return null;
        foreach (var key in new[] {"FontFile", "FontFile2", "FontFile3"})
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
        return dictionary?.TryGetValue("Flags", out var flags) == true &&
               _document.Reader.ResolveReference(flags) is CosInteger integer
            ? (integer.Value & 64) != 0
            : null;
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
}

public class PdSimpleFontModelAdapter : PdFontModelAdapter, IPDSimpleFont
{
    protected PdSimpleFontModelAdapter(PdfFont font, PdfDocument document, string objectType)
        : base(font, document, objectType) { }

    public bool? GetisStandard()
    {
        var name = Font.BaseFont;
        return name is null
            ? null
            : name is "Courier" or "Courier-Bold" or "Courier-Oblique" or "Courier-BoldOblique"
                or "Helvetica" or "Helvetica-Bold" or "Helvetica-Oblique" or "Helvetica-BoldOblique"
                or "Times-Roman" or "Times-Bold" or "Times-Italic" or "Times-BoldItalic"
                or "Symbol" or "ZapfDingbats";
    }

    public long? GetFirstChar() => ReadInteger("FirstChar");
    public long? GetLastChar() => ReadInteger("LastChar");

    public long? GetWidths_size() =>
        Font.Dictionary.TryGetValue("Widths", out var value) && value is CosArray widths
            ? widths.Values.Count
            : null;

    public string? GetEncoding()
    {
        if (!Font.Dictionary.TryGetValue("Encoding", out var value))
            return null;
        var encoding = Document.Reader.ResolveReference(value);
        return encoding switch
        {
            CosName name => name.Text,
            CosDictionary dictionary when dictionary.TryGetValue("BaseEncoding", out var baseEncoding) &&
                                          Document.Reader.ResolveReference(baseEncoding) is CosName baseName
                => baseName.Text,
            _ => null
        };
    }

    public bool? GetcontainsDifferences()
    {
        if (!Font.Dictionary.TryGetValue("Encoding", out var value))
            return false;
        var encoding = Document.Reader.ResolveReference(value);
        if (encoding is not CosDictionary dictionary)
            return false;
        return dictionary.TryGetValue("Differences", out _);
    }

    private long? ReadInteger(string key)
    {
        if (!Font.Dictionary.TryGetValue(key, out var value))
            return null;
        return Document.Reader.ResolveReference(value) is CosInteger integer
            ? integer.Value
            : null;
    }
}

public sealed class PdType1FontModelAdapter : PdSimpleFontModelAdapter, IPDType1Font
{
    internal PdType1FontModelAdapter(PdfFont font, PdfDocument document)
        : base(font, document, "PDType1Font") { }
}

public sealed class PdTrueTypeFontModelAdapter : PdSimpleFontModelAdapter, IPDTrueTypeFont
{
    internal PdTrueTypeFontModelAdapter(PdfFont font, PdfDocument document)
        : base(font, document, "PDTrueTypeFont") { }

    public bool? GetdifferencesAreUnicodeCompliant() => null;
}

public sealed class PdType3FontModelAdapter : PdSimpleFontModelAdapter, IPDType3Font
{
    internal PdType3FontModelAdapter(PdfFont font, PdfDocument document)
        : base(font, document, "PDType3Font") { }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName == "charStrings"
            ? GetCharStrings()
            : base.GetLinkedObjects(linkName);

    private IReadOnlyList<IModelObject> GetCharStrings()
    {
        if (!Font.Dictionary.TryGetValue("CharProcs", out var value) ||
            Document.Reader.ResolveDictionary(value) is not { } charProcs)
        {
            return Array.Empty<IModelObject>();
        }

        var resources = Font.Dictionary.TryGetValue("Resources", out var resourceValue)
            ? Document.Reader.ResolveDictionary(resourceValue)
            : null;

        var streams = new List<IModelObject>();
        foreach (var streamValue in charProcs.Entries.Values)
        {
            if (Document.Reader.ResolveReference(streamValue) is CosStream stream)
            {
                streams.Add(PdContentStreamModelAdapter.FromParserValue(
                    new PdfContentStream(stream),
                    resources,
                    Document.Reader));
            }
        }

        return streams.AsReadOnly();
    }
}

public sealed class PdCidFontModelAdapter : PdFontModelAdapter, IPDCIDFont
{
    internal PdCidFontModelAdapter(PdfFont font, PdfDocument document)
        : base(font, document, "PDCIDFont") { }

    public string? GetCIDToGIDMap()
    {
        if (!Font.Dictionary.TryGetValue("CIDToGIDMap", out var value))
            return null;
        return Document.Reader.ResolveReference(value) switch
        {
            CosName name => name.Text,
            CosStream => "Custom",
            _ => null
        };
    }

    public bool? GetcontainsCIDSet() =>
        GetFontDescriptor()?.TryGetValue("CIDSet", out _) == true;

    public bool? GetcidSetListsAllGlyphs() => null;

    internal CosDictionary? GetCidSystemInfo()
    {
        if (!Font.Dictionary.TryGetValue("CIDSystemInfo", out var value))
            return null;
        return Document.Reader.ResolveDictionary(value);
    }

    private CosDictionary? GetFontDescriptor()
    {
        if (!Font.Dictionary.TryGetValue("FontDescriptor", out var value))
            return null;
        return Document.Reader.ResolveDictionary(value);
    }
}

public sealed class PdType0FontModelAdapter : PdFontModelAdapter, IPDType0Font
{
    internal PdType0FontModelAdapter(PdfFont font, PdfDocument document)
        : base(font, document, "PDType0Font") { }

    public string? GetCIDFontOrdering() => GetCidSystemInfoValue("Ordering");
    public string? GetCIDFontRegistry() => GetCidSystemInfoValue("Registry");
    public long? GetCIDFontSupplement() => GetCidSystemInfoInteger("Supplement");
    public string? GetCMapOrdering() => GetCMapSystemInfoValue("Ordering");
    public string? GetCMapRegistry() => GetCMapSystemInfoValue("Registry");
    public long? GetCMapSupplement() => GetCMapSystemInfoInteger("Supplement");

    public string? GetcmapName()
    {
        if (!Font.Dictionary.TryGetValue("Encoding", out var value))
            return null;
        return Document.Reader.ResolveReference(value) switch
        {
            CosName name => name.Text,
            CosStream stream when stream.Dictionary.TryGetValue("CMapName", out var nameValue) &&
                                  Document.Reader.ResolveReference(nameValue) is CosName cmapName
                => cmapName.Text,
            CosDictionary dictionary when dictionary.TryGetValue("CMapName", out var nameValue) &&
                                          Document.Reader.ResolveReference(nameValue) is CosName cmapName
                => cmapName.Text,
            _ => null
        };
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "DescendantFonts" => GetDescendantFonts(),
            "Encoding" => GetEncodingCMap(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetDescendantFonts()
    {
        if (!Font.Dictionary.TryGetValue("DescendantFonts", out var value) ||
            Document.Reader.ResolveReference(value) is not CosArray array)
        {
            return Array.Empty<IModelObject>();
        }

        foreach (var item in array.Values)
        {
            if (Document.Reader.ResolveDictionary(item) is { } dictionary)
            {
                var descendant = new PdfFontFactory().Create(dictionary);
                return [new PdCidFontModelAdapter(descendant, Document)];
            }
        }

        return Array.Empty<IModelObject>();
    }

    private IReadOnlyList<IModelObject> GetEncodingCMap()
    {
        if (!Font.Dictionary.TryGetValue("Encoding", out var value))
            return Array.Empty<IModelObject>();
        var resolved = Document.Reader.ResolveReference(value);
        return resolved switch
        {
            CosName name => [new PdCMapModelAdapter(name.Text)],
            CosDictionary dictionary => [new PdCMapModelAdapter(dictionary, Document.Reader)],
            CosStream stream => [new PdCMapModelAdapter(stream, Document.Reader)],
            _ => Array.Empty<IModelObject>()
        };
    }

    private string? GetCidSystemInfoValue(string key) =>
        GetDescendantCidFont()?.GetCidSystemInfo() is { } dictionary &&
        dictionary.TryGetValue(key, out var value) &&
        Document.Reader.ResolveReference(value) is CosString text
            ? text.Text
            : null;

    private long? GetCidSystemInfoInteger(string key) =>
        GetDescendantCidFont()?.GetCidSystemInfo() is { } dictionary &&
        dictionary.TryGetValue(key, out var value) &&
        Document.Reader.ResolveReference(value) is CosInteger integer
            ? integer.Value
            : null;

    private string? GetCMapSystemInfoValue(string key) =>
        GetEncodingDictionary()?.TryGetValue("CIDSystemInfo", out var systemInfo) == true &&
        Document.Reader.ResolveDictionary(systemInfo) is { } dictionary &&
        dictionary.TryGetValue(key, out var value) &&
        Document.Reader.ResolveReference(value) is CosString text
            ? text.Text
            : null;

    private long? GetCMapSystemInfoInteger(string key) =>
        GetEncodingDictionary()?.TryGetValue("CIDSystemInfo", out var systemInfo) == true &&
        Document.Reader.ResolveDictionary(systemInfo) is { } dictionary &&
        dictionary.TryGetValue(key, out var value) &&
        Document.Reader.ResolveReference(value) is CosInteger integer
            ? integer.Value
            : null;

    private PdCidFontModelAdapter? GetDescendantCidFont() =>
        GetDescendantFonts().OfType<PdCidFontModelAdapter>().FirstOrDefault();

    private CosDictionary? GetEncodingDictionary()
    {
        if (!Font.Dictionary.TryGetValue("Encoding", out var value))
            return null;
        return Document.Reader.ResolveDictionary(value) ??
               (Document.Reader.ResolveReference(value) as CosStream)?.Dictionary;
    }
}

public class PdCMapModelAdapter : GenericModelObject, IPDCMap
{
    private readonly CosDictionary? _dictionary;
    private readonly CosStream? _stream;
    private readonly string? _name;
    private readonly PdfDocumentReader? _reader;
    private readonly HashSet<CosDictionary> _path;

    public PdCMapModelAdapter(string name) : this(name, "PDCMap") { }

    protected PdCMapModelAdapter(string name, string objectType)
        : base(objectType)
    {
        _name = name;
        _path = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
    }

    public PdCMapModelAdapter(
        CosDictionary dictionary,
        PdfDocumentReader reader,
        string objectType = "PDCMap",
        HashSet<CosDictionary>? path = null)
        : base(objectType)
    {
        _dictionary = dictionary;
        _reader = reader;
        _path = path is null
            ? new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance)
            : new HashSet<CosDictionary>(path, ReferenceEqualityComparer.Instance);
        _path.Add(dictionary);
    }

    public PdCMapModelAdapter(
        CosStream stream,
        PdfDocumentReader reader,
        string objectType = "PDCMap",
        HashSet<CosDictionary>? path = null)
        : this(stream.Dictionary, reader, objectType, path)
    {
        _stream = stream;
    }

    public string? GetCMapName() =>
        _name ??
        (_dictionary?.TryGetValue("CMapName", out var value) == true
            ? (_reader?.ResolveReference(value) ?? value) is CosName name ? name.Text : null
            : null);

    public bool? GetcontainsEmbeddedFile() => GetEmbeddedStream() is not null;

    public string? Getentries() => _dictionary is null
        ? null
        : string.Join("&", _dictionary.Entries.Keys);

    public string? GetobjectKey() => null;

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "UseCMap" => GetUseCMap(),
            "embeddedFile" => GetEmbeddedFile(),
            _ => base.GetLinkedObjects(linkName)
        };

    private IReadOnlyList<IModelObject> GetUseCMap()
    {
        if (_dictionary?.TryGetValue("UseCMap", out var value) != true)
            return Array.Empty<IModelObject>();
        var resolved = _reader?.ResolveReference(value) ?? value;
        return resolved switch
        {
            CosName name => [new PdReferencedCMapModelAdapter(name.Text)],
            CosStream stream => _path.Contains(stream.Dictionary)
                ? Array.Empty<IModelObject>()
                : [new PdReferencedCMapModelAdapter(stream, _reader!, _path)],
            CosDictionary dictionary => _path.Contains(dictionary)
                ? Array.Empty<IModelObject>()
                : [new PdReferencedCMapModelAdapter(dictionary, _reader!, _path)],
            _ => Array.Empty<IModelObject>()
        };
    }

    private IReadOnlyList<IModelObject> GetEmbeddedFile()
    {
        var stream = GetEmbeddedStream();
        return stream is null || _reader is null
            ? Array.Empty<IModelObject>()
            : [new PdCMapFileModelAdapter(stream, _dictionary)];
    }

    private CosStream? GetEmbeddedStream()
    {
        if (_dictionary is null || _reader is null)
            return _stream;
        if (_stream is not null)
            return _stream;
        if (_dictionary.TryGetValue("CMap", out var value) &&
            _reader.ResolveReference(value) is CosStream stream)
        {
            return stream;
        }

        return null;
    }
}

public sealed class PdReferencedCMapModelAdapter : PdCMapModelAdapter, IPDReferencedCMap
{
    public PdReferencedCMapModelAdapter(string name) : base(name, "PDReferencedCMap") { }

    public PdReferencedCMapModelAdapter(CosDictionary dictionary, PdfDocumentReader reader)
        : base(dictionary, reader, "PDReferencedCMap") { }

    internal PdReferencedCMapModelAdapter(
        CosDictionary dictionary,
        PdfDocumentReader reader,
        HashSet<CosDictionary> path)
        : base(dictionary, reader, "PDReferencedCMap", path) { }

    public PdReferencedCMapModelAdapter(CosStream stream, PdfDocumentReader reader)
        : base(stream, reader, "PDReferencedCMap") { }

    internal PdReferencedCMapModelAdapter(
        CosStream stream,
        PdfDocumentReader reader,
        HashSet<CosDictionary> path)
        : base(stream, reader, "PDReferencedCMap", path) { }
}

internal sealed class PdCMapFileModelAdapter : GenericModelObject, ICMapFile
{
    private readonly CosStream _stream;
    private readonly CosDictionary? _parent;

    public PdCMapFileModelAdapter(CosStream stream, CosDictionary? parent)
        : base("CMapFile")
    {
        _stream = stream;
        _parent = parent;
    }

    public long? GetWMode()
    {
        try
        {
            return new CMapParser().Parse(_stream.RawData).WritingMode;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public long? GetdictWMode() =>
        _parent?.TryGetValue("WMode", out var value) == true &&
        value is CosInteger integer
            ? integer.Value
            : null;

    public long? GetmaximalCID() => null;
}

internal sealed class FontProgramModelAdapter : GenericModelObject, IFontProgram
{
    public FontProgramModelAdapter() : base("FontProgram") { }
}

internal sealed class CosUnicodeNameModelAdapter : GenericModelObject, ICosUnicodeName
{
    private readonly byte[] _name;

    public CosUnicodeNameModelAdapter(byte[] name) : base("CosUnicodeName")
    {
        _name = name.ToArray();
    }

    public string? GetinternalRepresentation() => System.Text.Encoding.Latin1.GetString(_name);

    public bool? GetisValidUtf8()
    {
        try
        {
            _ = new System.Text.UTF8Encoding(false, true).GetString(_name);
            return true;
        }
        catch (System.Text.DecoderFallbackException)
        {
            return false;
        }
    }

    public string? GetunicodeValue()
    {
        try
        {
            return new System.Text.UTF8Encoding(false, true).GetString(_name);
        }
        catch (System.Text.DecoderFallbackException)
        {
            return null;
        }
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
    private readonly string? _documentLanguage;
    private readonly string? _flavour;

    public PdStructTreeRootModelAdapter(PdfStructure structure, PdfDocumentReader reader,
        string? documentLanguage = null, string? flavour = null) : base("PDStructTreeRoot")
    {
        _structure = structure;
        _reader = reader;
        _documentLanguage = documentLanguage;
        _flavour = flavour;
        _roleMap = structure.Dictionary.TryGetValue("RoleMap", out var roleMapValue)
            ? reader.ResolveDictionary(roleMapValue)
            : null;
    }

    public string? GetkidsStandardTypes()
    {
        var types = GetValidatedChildren()
            .Select(child => child.GetstandardType())
            .ToArray();
        if (types.Any(type => type is null))
            throw new NotSupportedException("A structure-tree-root child has an unresolved standard type.");
        return string.Join("&", types);
    }

    public bool? GethasContentItems() =>
        GetValidatedChildren().Any(child => child.GethasContentItems() == true);

    public string? GetfirstChildStandardTypeNamespaceURL() =>
        GetValidatedChildren().FirstOrDefault()?.NamespaceUrl;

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
        {
            if (!dictionary.TryGetValue("S", out _))
                return Array.Empty<PdStructElemModelAdapter>();
            return [CreateChild(dictionary)];
        }

        if (resolved is not CosArray array)
            return Array.Empty<PdStructElemModelAdapter>();
        var result = new List<PdStructElemModelAdapter>();
        foreach (var item in array.Values)
        {
            var child = _reader.ResolveDictionary(item);
            if (child is not null && child.TryGetValue("S", out _))
                result.Add(CreateChild(child));
        }

        return result.AsReadOnly();
    }

    private IReadOnlyList<PdStructElemModelAdapter> GetValidatedChildren()
    {
        if (!_structure.Dictionary.TryGetValue("K", out var kValue))
            return Array.Empty<PdStructElemModelAdapter>();
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosDictionary dictionary)
        {
            if (!dictionary.TryGetValue("S", out _))
                throw new NotSupportedException("A structure-tree-root child has no structure type.");
            return [CreateChild(dictionary)];
        }

        if (resolved is not CosArray array)
            throw new NotSupportedException("The structure-tree-root /K value is malformed or unresolved.");
        var result = new List<PdStructElemModelAdapter>();
        foreach (var item in array.Values)
        {
            var child = _reader.ResolveDictionary(item);
            if (child is null || !child.TryGetValue("S", out _))
                throw new NotSupportedException("A structure-tree-root child is malformed or unresolved.");
            result.Add(CreateChild(child));
        }

        return result.AsReadOnly();
    }

    private PdStructElemModelAdapter CreateChild(CosDictionary dictionary) =>
        PdStructElemModelAdapter.FromParserValue(dictionary, _reader, _roleMap,
            documentLanguage: _documentLanguage, flavour: _flavour) as PdStructElemModelAdapter
        ?? throw new InvalidOperationException("Structure element adapter creation failed.");
}