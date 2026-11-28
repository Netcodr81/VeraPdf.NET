using VeraPdf.Library.Validation.Gf.Model.Cos;
using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.PDLayer;
using VeraPdf.Model.SELayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Validation.Gf.Model.Pd;

public sealed class PdStructElemModelAdapter : GenericModelObject, IPDStructElem, ISEDocument,
    ISEDocumentFragment, ISEArtifact, ISEPart, ISEDiv, ISEP, ISEH, ISEHn, ISESpan,
    ISEL, ISELI, ISELbl, ISELBody, ISETable, ISETHead, ISETBody, ISETFoot,
    ISETR, ISETD, ISETH, ISECaption, ISEFigure, ISEFormula, ISECode, ISEQuote,
    ISELink, ISEAnnot, ISEAside, ISEIndex, ISENonStruct, ISENonStandard,
    ISEMarkedContent
{
    private readonly CosDictionary _element;
    private readonly PdfDocumentReader _reader;
    private readonly CosDictionary? _roleMap;
    private readonly CosDictionary? _parent;

    private PdStructElemModelAdapter(
        CosDictionary element,
        PdfDocumentReader reader,
        CosDictionary? roleMap,
        CosDictionary? parent) : base("PDStructElem")
    {
        _element = element;
        _reader = reader;
        _roleMap = roleMap;
        _parent = parent;
    }

    public static IPDStructElem FromParserValue(
        CosDictionary element,
        PdfDocumentReader reader,
        CosDictionary? roleMap = null,
        CosDictionary? parent = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(reader);
        return new PdStructElemModelAdapter(element, reader, roleMap, parent);
    }

    public string? GetparentStandardType()
    {
        if (_parent is null)
            return null;
        var parentType = ReadName(_parent, "S");
        return ResolveStandardType(parentType);
    }

    public string? GetnamespaceAndTag()
    {
        var type = ReadName(_element, "S");
        if (type is null)
            return null;
        if (_element.TryGetValue("NS", out var nsValue))
        {
            var ns = _reader.ResolveDictionary(nsValue);
            var uri = ns is not null && ns.TryGetValue("NS", out var uriValue)
                ? uriValue is CosString text ? text.Text : null
                : null;
            return uri is null ? type : uri + ":" + type;
        }
        return type;
    }

    public string? GetvalueS() => ReadName(_element, "S");
    public string? GetstandardType() => ResolveStandardType(ReadName(_element, "S"));
    public bool? GetcontainsLang() => _element.TryGetValue("Lang", out _);
    public string? GetparentLang()
    {
        if (_parent is null)
            return null;
        var value = ReadValue(_parent, "Lang");
        return value is CosString text ? text.Text : null;
    }
    public string? GetremappedStandardType()
    {
        var type = ReadName(_element, "S");
        return type is null ? null : ResolveStandardType(type);
    }
    public string? GetAlt() => ReadString("Alt");
    public string? GetActualText() => ReadString("ActualText");
    public string? GetE() => ReadString("E");
    public bool? GetcircularMappingExist()
    {
        var type = ReadName(_element, "S");
        if (type is null || _roleMap is null)
            return false;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (type is not null && visited.Add(type))
        {
            if (!TryResolveRoleMap(type, out var next))
                return false;
            if (next == type)
                return true;
            type = next;
        }
        return true;
    }
    public string? GetroleMapToSameNamespaceTag() => null;
    public bool? GetcontainsParent() => _element.TryGetValue("P", out _);
    public bool? GetisGrouping()
    {
        var type = ReadName(_element, "S");
        return type is not null &&
               type is "Document" or "Part" or "Div" or "Sect" or "Art" or "BlockQuote" or
               "TOC" or "TOCI" or "Index" or "Table" or "L" or "BibEntry";
    }

    public string? GetkidsStandardTypes()
    {
        if (!_element.TryGetValue("K", out var kValue))
            return null;
        var resolved = _reader.ResolveReference(kValue);
        var types = new List<string>();
        if (resolved is CosArray array)
        {
            foreach (var item in array.Values)
            {
                var child = _reader.ResolveDictionary(item);
                if (child is not null)
                {
                    var type = ResolveStandardType(ReadName(child, "S"));
                    if (type is not null)
                        types.Add(type);
                }
            }
        }
        else if (resolved is CosDictionary dictionary)
        {
            var type = ResolveStandardType(ReadName(dictionary, "S"));
            if (type is not null)
                types.Add(type);
        }
        return types.Count == 0 ? null : string.Join("&", types);
    }

    public bool? GethasContentItems()
    {
        if (!_element.TryGetValue("K", out var kValue))
            return false;
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosInteger or CosDictionary)
            return true;
        if (resolved is CosArray array)
            return array.Values.Any(item =>
                item is CosInteger ||
                _reader.ResolveDictionary(item) is not null);
        return false;
    }

    public string? Gettag() => ReadName(_element, "S");
    public string? GetLang() => ReadString("Lang");
    public string? GetinheritedLang() => ReadString("Lang") ?? GetparentLang();
    public bool? GetisNotMappedToStandardType()
    {
        var type = ReadName(_element, "S");
        return type is not null &&
               ResolveStandardType(type) is null;
    }

    public IReadOnlyList<string>? GetparentsTags()
    {
        var tags = new List<string>();
        if (ReadName(_element, "S") is { } own)
            tags.Add(own);
        if (_parent is not null && ReadName(_parent, "S") is { } parent)
            tags.Add(parent);
        return tags.Count == 0 ? null : tags.AsReadOnly();
    }
    public string? GetparentStructureTag() => ReadName(_parent, "S");
    public bool? GetisTaggedContent() => _element.TryGetValue("S", out _);
    public string? GetparentStructureElementObjectKey() => null;
    public string? GetparentStandardTag() => GetparentStandardType();
    public bool? GetisSignature() => false;
    public bool? GetisArtifact()
    {
        var type = ReadName(_element, "S");
        return type is "Artifact";
    }

    public bool? GethasCorrectNestingLevel()
    {
        var type = ReadName(_element, "S");
        if (type is "H")
            return true;
        if (type is "H1" or "H2" or "H3" or "H4" or "H5" or "H6")
            return true;
        return null;
    }
    public long? GetnestingLevel()
    {
        var type = ReadName(_element, "S");
        if (type is "H")
            return null;
        if (type?.Length == 2 && type[0] == 'H' &&
            type[1] is >= '1' and <= '6')
            return type[1] - '0';
        return null;
    }
    public string? GetListNumbering()
    {
        var value = ReadAttribute("ListNumbering");
        return value is CosName name ? name.Text : null;
    }
    public bool? GetcontainsLabels()
    {
        foreach (var child in GetChildDictionaries())
            if (ReadName(child, "S") is "Lbl")
                return true;
        return false;
    }
    public bool? GetuseHeadersAndIdOrScope()
    {
        var headers = GetDescendants()
            .Where(child => ReadName(child, "S") is "TH")
            .ToArray();
        if (headers.Length == 0)
            return true;
        foreach (var header in headers)
        {
            var scope = ReadAttribute(header, "Scope");
            var id = ReadAttribute(header, "ID");
            var headersAttribute = ReadAttribute(header, "Headers");
            if (scope is null && id is null && headersAttribute is null)
                return false;
        }
        return true;
    }
    public long? GetcolumnSpan() => ReadInteger("ColSpan");
    public long? GetrowSpan() => ReadInteger("RowSpan");
    public long? GetnumberOfRowWithWrongColumnSpan() => null;
    public long? GetnumberOfColumnWithWrongRowSpan() => null;
    public long? GetwrongColumnSpan() => null;
    public long? GetColSpan() => ReadInteger("ColSpan");
    public long? GetRowSpan() => ReadInteger("RowSpan");
    public bool? GethasIntersection() => null;
    public bool? GethasConnectedHeader() => null;
    public string? GetunknownHeaders() => null;

    private long? ReadInteger(string name)
    {
        var value = ReadValue(_element, name);
        return value is CosInteger integer ? integer.Value : null;
    }

    private CosValue? ReadAttribute(string name)
    {
        return ReadAttribute(_element, name);
    }

    private CosValue? ReadAttribute(CosDictionary element, string name)
    {
        if (!element.TryGetValue("A", out var attributesValue))
            return null;
        if (attributesValue is CosArray attributesArray)
        {
            foreach (var item in attributesArray.Values)
            {
                var arrayAttributes = _reader.ResolveDictionary(item);
                if (arrayAttributes is not null &&
                    arrayAttributes.TryGetValue(name, out var arrayValue))
                    return _reader.ResolveReference(arrayValue);
            }
            return null;
        }
        var directAttributes = _reader.ResolveDictionary(attributesValue);
        return directAttributes is not null &&
               directAttributes.TryGetValue(name, out var directValue)
            ? _reader.ResolveReference(directValue)
            : null;
    }

    private IReadOnlyList<CosDictionary> GetDescendants()
    {
        var result = new List<CosDictionary>();
        var pending = new Queue<CosDictionary>(GetChildDictionaries());
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            result.Add(current);
            foreach (var child in GetChildDictionaries(current))
                pending.Enqueue(child);
        }
        return result.AsReadOnly();
    }

    private IReadOnlyList<CosDictionary> GetChildDictionaries(CosDictionary element)
    {
        var result = new List<CosDictionary>();
        if (!element.TryGetValue("K", out var kValue))
            return result.AsReadOnly();
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosDictionary dictionary)
            result.Add(dictionary);
        else if (resolved is CosArray array)
            foreach (var item in array.Values)
            {
                var child = _reader.ResolveDictionary(item);
                if (child is not null)
                    result.Add(child);
            }
        return result.AsReadOnly();
    }

    private IReadOnlyList<CosDictionary> GetChildDictionaries()
    {
        var result = new List<CosDictionary>();
        if (!_element.TryGetValue("K", out var kValue))
            return result.AsReadOnly();
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosDictionary dictionary)
            result.Add(dictionary);
        else if (resolved is CosArray array)
            foreach (var item in array.Values)
            {
                var child = _reader.ResolveDictionary(item);
                if (child is not null)
                    result.Add(child);
            }
        return result.AsReadOnly();
    }

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "K" => GetChildElements(),
            "S" => ReadName(_element, "S") is { } type
                ? [CosNameModelAdapter.FromInternalRepresentation(type)]
                : Array.Empty<IModelObject>(),
            "Lang" => ReadString("Lang") is { } lang
                ? [new CosStringModelAdapterStub(lang)]
                : Array.Empty<IModelObject>(),
            "alt" => ReadString("Alt") is { } alt
                ? StringLink(System.Text.Encoding.UTF8.GetBytes(alt))
                : Array.Empty<IModelObject>(),
            "actualText" => ReadString("ActualText") is { } actual
                ? StringLink(System.Text.Encoding.UTF8.GetBytes(actual))
                : Array.Empty<IModelObject>(),
            _ => base.GetLinkedObjects(linkName)
        };

    public string? Getentries() => string.Join("&", _element.Entries.Keys);
    public string? GetobjectKey() => null;

    private static IReadOnlyList<IModelObject> StringLink(byte[] bytes)
    {
        var adapter = CosStringModelAdapter.FromParserValue(
            new CosString(bytes, false, true, 0));
        return adapter is null ? Array.Empty<IModelObject>() : [adapter];
    }

    private IReadOnlyList<IModelObject> GetChildElements()
    {
        if (!_element.TryGetValue("K", out var kValue))
            return Array.Empty<IModelObject>();
        var resolved = _reader.ResolveReference(kValue);
        if (resolved is CosDictionary dictionary)
            return [new PdStructElemModelAdapter(dictionary, _reader, _roleMap, _element)];
        if (resolved is not CosArray array)
            return Array.Empty<IModelObject>();
        var result = new List<IModelObject>();
        foreach (var item in array.Values)
        {
            var child = _reader.ResolveDictionary(item);
            if (child is not null)
                result.Add(new PdStructElemModelAdapter(child, _reader, _roleMap, _element));
        }
        return result.AsReadOnly();
    }

    private string? ResolveStandardType(string? type)
    {
        if (type is null)
            return null;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var current = type;
        while (current is not null && visited.Add(current))
        {
            if (!TryResolveRoleMap(current, out var next))
                break;
            if (next is null || next == current)
                break;
            current = next;
        }
        return current is not null && IsStandardStructureType(current) ? current : null;
    }

    private bool TryResolveRoleMap(string type, out string? next)
    {
        next = null;
        if (_roleMap is null)
            return IsStandardStructureType(type);
        if (!_roleMap.TryGetValue(type, out var value))
            return IsStandardStructureType(type);
        next = _reader.ResolveDictionary(value) is { } target
            ? ReadName(target, "N")
            : value is CosName name ? name.Text : null;
        return next is not null;
    }

    private static bool IsStandardStructureType(string type) =>
        type is "Document" or "Part" or "Art" or "Sect" or "Div" or "BlockQuote" or
        "Caption" or "TOC" or "TOCI" or "Index" or "NonStruct" or "Private" or
        "P" or "H" or "H1" or "H2" or "H3" or "H4" or "H5" or "H6" or "L" or
        "LI" or "Lbl" or "LBody" or "Table" or "TR" or "TH" or "TD" or "THead" or
        "TBody" or "TFoot" or "Span" or "Quote" or "Note" or "Reference" or "BibEntry" or
        "Code" or "Link" or "Annot" or "Ruby" or "RB" or "RT" or "RP" or "Warichu" or
        "WP" or "WT" or "Form" or "Formula" or "Figure";

    private string? ReadString(string name)
    {
        var value = ReadValue(_element, name);
        return value is CosString text ? text.Text : null;
    }

    private CosValue? ReadValue(CosDictionary? dictionary, string name)
    {
        if (dictionary is null ||
            !dictionary.TryGetValue(name, out var value))
            return null;
        return _reader.ResolveReference(value);
    }

    private string? ReadName(CosDictionary? dictionary, string name)
    {
        var value = ReadValue(dictionary, name);
        return value is CosName nameValue ? nameValue.Text : null;
    }

    private sealed class CosStringModelAdapterStub : GenericModelObject
    {
        public CosStringModelAdapterStub(string value) : base("CosLang")
        {
        }
    }
}
