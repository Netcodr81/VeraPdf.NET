using VeraPdf.Library.Accessibility;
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
    private const string InvalidHeaderIdentifier = "<invalid>";
    private readonly CosDictionary _element;
    private readonly PdfDocumentReader _reader;
    private readonly CosDictionary? _roleMap;
    private readonly CosDictionary? _parent;
    private readonly string? _documentLanguage;
    private readonly string? _flavour;

    private PdStructElemModelAdapter(
        CosDictionary element,
        PdfDocumentReader reader,
        CosDictionary? roleMap,
        CosDictionary? parent,
        string? documentLanguage,
        string? flavour) : base("PDStructElem")
    {
        _element = element;
        _reader = reader;
        _roleMap = roleMap;
        _parent = parent;
        _documentLanguage = documentLanguage;
        _flavour = flavour;
    }

    public static IPDStructElem FromParserValue(
        CosDictionary element,
        PdfDocumentReader reader,
        CosDictionary? roleMap = null,
        CosDictionary? parent = null,
        string? documentLanguage = null,
        string? flavour = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(reader);
        return new PdStructElemModelAdapter(element, reader, roleMap, parent, documentLanguage, flavour);
    }

    internal CosDictionary Element => _element;

    public string? GetparentStandardType()
    {
        var parent = ParentDictionary;
        if (parent is null)
            return null;
        var parentType = ReadName(parent, "S");
        return ResolveStandardType(parentType);
    }

    public string? GetnamespaceAndTag()
    {
        var type = ReadName(_element, "S");
        if (type is null)
            return null;
        var uri = ReadNamespaceUri(NamespaceDictionary);
        return uri is null ? type : uri + ":" + type;
    }

    public string? GetvalueS() => ReadName(_element, "S");
    public string? GetstandardType() => ResolveStandardType(ReadName(_element, "S"));
    public bool? GetcontainsLang() => _element.TryGetValue("Lang", out _);

    public string? GetparentLang()
    {
        var parent = ParentDictionary;
        if (parent is null)
            return null;
        var value = ReadValue(parent, "Lang");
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

    public string? GetroleMapToSameNamespaceTag()
    {
        var type = ReadName(_element, "S");
        var namespaceDictionary = NamespaceDictionary;
        if (type is null ||
            namespaceDictionary is null ||
            !namespaceDictionary.TryGetValue("RoleMapNS", out var roleMapValue) ||
            _reader.ResolveDictionary(roleMapValue) is not { } roleMap ||
            !roleMap.TryGetValue(type, out var mappedValue) ||
            _reader.ResolveReference(mappedValue) is not CosName mappedType ||
            mappedType.Text == type)
            return null;

        var uri = ReadNamespaceUri(namespaceDictionary);
        return uri is null ? type : uri + ":" + type;
    }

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
        if (IsContentItem(resolved))
            return true;
        if (resolved is CosArray array && array.Values.Any(IsContentItem))
            return true;
        return false;
    }

    private bool IsContentItem(CosValue? value)
    {
        value = value is null ? null : _reader.ResolveReference(value);
        if (value is CosInteger)
            return true;
        if (value is not CosDictionary dictionary)
            return false;
        return ReadName(dictionary, "Type") is "MCR" or "OBJR" ||
               dictionary.TryGetValue("MCID", out _) ||
               dictionary.TryGetValue("Obj", out _);
    }

    public string? Gettag() => ReadName(_element, "S");
    public string? GetLang() => ReadString("Lang");

    public string? GetinheritedLang()
    {
        var language = ReadString("Lang");
        if (language is not null)
            return language;

        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var ancestor = ParentDictionary;
        while (ancestor is not null && visited.Add(ancestor))
        {
            if (ReadValue(ancestor, "Lang") is CosString text)
                return text.Text;
            ancestor = ReadDictionary(ancestor, "P");
        }

        return _documentLanguage;
    }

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
        if (ParentDictionary is { } parentDictionary && ReadName(parentDictionary, "S") is { } parent)
            tags.Add(parent);
        return tags.Count == 0 ? null : tags.AsReadOnly();
    }

    public string? GetparentStructureTag() => ReadName(ParentDictionary, "S");
    public bool? GetisTaggedContent() => _element.TryGetValue("S", out _);

    public string? GetparentStructureElementObjectKey() =>
        PdfStructureAssociations.GetObjectKey(_element, _reader);

    public string? GetparentStandardTag() => GetparentStandardType();
    public bool? GetisSignature() => false;

    public bool? GetisArtifact()
    {
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        CosDictionary? current = _element;
        while (current is not null)
        {
            if (!visited.Add(current))
                return null;
            if (ReadName(current, "S") == "Artifact")
                return true;
            if (current.TryGetValue("P", out var parentValue))
            {
                current = _reader.ResolveDictionary(parentValue);
                if (current is null)
                    return null;
            }
            else if (ReferenceEquals(current, _element))
            {
                current = _parent;
            }
            else
            {
                current = null;
            }
        }

        return false;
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
        var layout = GetTableLayout();
        if (layout is null || layout.Rows.Count == 0)
            return true;

        if (AllHeadersHaveScope(layout))
            return true;

        var cells = layout.Cells
            .SelectMany(row => row)
            .Where(cell => cell is not null)
            .Select(cell => cell!)
            .Where(cell => ResolveStandardType(ReadName(cell.Element, "S")) == "TD")
            .DistinctBy(cell => cell.Element, ReferenceEqualityComparer.Instance);
        foreach (var cell in cells)
        {
            if (cell.Row == 0 && cell.Column == 0)
                continue;
            if (!HasValidHeaderReferences(cell.Element, layout) &&
                !HasAutomaticHeaderAssociation(cell, layout))
                return false;
        }

        return true;
    }

    public long? GetcolumnSpan() => GetTableLayout()?.ColumnSpan;
    public long? GetrowSpan() => ReadInteger("RowSpan");

    public long? GetnumberOfRowWithWrongColumnSpan() =>
        GetTableLayout()?.NumberOfRowWithWrongColumnSpan;

    public long? GetnumberOfColumnWithWrongRowSpan() =>
        GetTableLayout()?.NumberOfColumnWithWrongRowSpan;

    public long? GetwrongColumnSpan() => GetTableLayout()?.WrongColumnSpan;
    public long? GetColSpan() => ReadInteger("ColSpan");
    public long? GetRowSpan() => ReadInteger("RowSpan");
    public bool? GethasIntersection() => null;

    public bool? GethasConnectedHeader()
    {
        var table = FindNearestTableAncestor();
        if (table is null || GetTableLayout(table) is not { } layout)
            return null;
        if (AllHeadersHaveScope(layout))
            return null;
        var placement = FindCellPlacement(_element, layout);
        if (placement is null || placement.Row == 0 && placement.Column == 0)
            return null;

        return HasValidHeaderReferences(_element, layout) ||
               HasAutomaticHeaderAssociation(placement, layout);
    }

    private bool AllHeadersHaveScope(TableLayout layout) =>
        layout.Cells
            .SelectMany(row => row)
            .Where(cell => cell is not null)
            .Select(cell => cell!)
            .Where(cell => ResolveStandardType(ReadName(cell.Element, "S")) == "TH")
            .DistinctBy(cell => cell.Element, ReferenceEqualityComparer.Instance)
            .All(cell => HasScopeAttribute(cell.Element));

    private bool HasScopeAttribute(CosDictionary element) =>
        ReadAttribute(element, "Scope") is CosName {Text: "Row" or "Column" or "Both"};

    public string? GetunknownHeaders()
    {
        if (!HasAttribute(_element, "Headers"))
            return string.Empty;
        if (ReadAttribute("Headers") is not CosArray headers)
            return InvalidHeaderIdentifier;
        return string.Join("&", GetUnknownHeaderIds(headers));
    }

    private IReadOnlyList<string> GetUnknownHeaderIds(CosArray headers)
    {
        var table = FindNearestTableAncestor();
        if (table is null)
        {
            var identifiers = new List<string>();
            foreach (var value in headers.Values)
                identifiers.Add(ReadIdentifier(value) ?? InvalidHeaderIdentifier);

            return identifiers.AsReadOnly();
        }

        var availableHeaderIds = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<CosDictionary>();
        var children = GetChildDictionaries(table);
        for (var index = children.Count - 1; index >= 0; index--)
            pending.Push(children[index]);
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance) {table};
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
                continue;
            var type = ResolveStandardType(ReadName(current, "S"));
            if (type is "Table" or "TH")
            {
                if (type == "TH" && ReadIdentifier(ReadValue(current, "ID")) is { } id)
                    availableHeaderIds.Add(id);
                continue;
            }

            children = GetChildDictionaries(current);
            for (var index = children.Count - 1; index >= 0; index--)
                pending.Push(children[index]);
        }

        var result = new List<string>();
        foreach (var value in headers.Values)
        {
            var identifier = ReadIdentifier(value);
            if (identifier is null)
            {
                result.Add(InvalidHeaderIdentifier);
                continue;
            }

            if (!availableHeaderIds.Contains(identifier))
                result.Add(identifier);
        }

        return result.AsReadOnly();
    }

    private CosDictionary? FindNearestTableAncestor()
    {
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var current = ParentDictionary;
        while (current is not null && visited.Add(current))
        {
            if (ResolveStandardType(ReadName(current, "S")) == "Table")
                return current;
            current = ReadDictionary(current, "P");
        }

        return null;
    }

    private bool HasValidHeaderReferences(CosDictionary cell, TableLayout layout)
    {
        if (ReadAttribute(cell, "Headers") is not CosArray headers || headers.Values.Count == 0)
            return false;
        var availableHeaderIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in layout.Cells.SelectMany(row => row)
                     .Where(candidate => candidate is not null)
                     .Select(candidate => candidate!)
                     .Where(candidate => ResolveStandardType(ReadName(candidate.Element, "S")) == "TH"))
        {
            if (ReadIdentifier(ReadValue(candidate.Element, "ID")) is { } id)
                availableHeaderIds.Add(id);
        }

        return headers.Values.All(value =>
            ReadIdentifier(value) is { } identifier && availableHeaderIds.Contains(identifier));
    }

    private bool HasAutomaticHeaderAssociation(TableCellPlacement cell, TableLayout layout)
    {
        if (!SupportsAutomaticHeaderInference)
            return false;

        for (var column = cell.Column; column < cell.Column + cell.ColumnSpan; column++)
        {
            var headerFound = false;
            for (var row = cell.Row - 1; row >= 0; row--)
            {
                var header = GetCellAt(layout, row, column);
                if (header is null)
                    continue;
                if (HasScope(header.Element, row, column, "Column"))
                    return true;
                if (ResolveStandardType(ReadName(header.Element, "S")) == "TH")
                    headerFound = true;
                else if (headerFound)
                    break;
            }
        }

        for (var row = cell.Row; row < cell.Row + cell.RowSpan && row < layout.Cells.Count; row++)
        {
            var headerFound = false;
            for (var column = cell.Column - 1; column >= 0; column--)
            {
                var header = GetCellAt(layout, row, column);
                if (header is null)
                    continue;
                if (HasScope(header.Element, row, column, "Row"))
                    return true;
                if (ResolveStandardType(ReadName(header.Element, "S")) == "TH")
                    headerFound = true;
                else if (headerFound)
                    break;
            }
        }

        return false;
    }

    private bool HasScope(CosDictionary element, int row, int column, string expectedScope)
    {
        if (ResolveStandardType(ReadName(element, "S")) != "TH")
            return false;
        var scope = ReadAttribute(element, "Scope") is CosName name ? name.Text : null;
        if (scope is null && SupportsAutomaticHeaderInference)
            scope = row == 0 && column == 0
                ? "Both"
                : row == 0
                    ? "Column"
                    : column == 0
                        ? "Row"
                        : "Both";
        return scope == "Both" || scope == expectedScope;
    }

    private bool SupportsAutomaticHeaderInference =>
        _flavour?.Contains("PDFUA_2", StringComparison.OrdinalIgnoreCase) == true ||
        _flavour?.Contains("WTPDF_1_0", StringComparison.OrdinalIgnoreCase) == true;

    private static TableCellPlacement? FindCellPlacement(CosDictionary element, TableLayout layout) =>
        layout.Cells.SelectMany(row => row)
            .FirstOrDefault(cell => cell is not null && ReferenceEquals(cell.Element, element));

    private static TableCellPlacement? GetCellAt(TableLayout layout, int row, int column) =>
        row < 0 || row >= layout.Cells.Count || column < 0 || column >= layout.Cells[row].Count
            ? null
            : layout.Cells[row][column];

    private string? ReadIdentifier(CosValue? value) =>
        value is null
            ? null
            : _reader.ResolveReference(value) switch
            {
                CosString text => text.Text,
                _ => null
            };

    private bool HasAttribute(CosDictionary element, string name)
    {
        if (!element.TryGetValue("A", out var attributesValue))
            return false;

        var attributes = _reader.ResolveReference(attributesValue);
        if (attributes is CosDictionary dictionary)
            return dictionary.TryGetValue(name, out _);
        if (attributes is CosArray array)
        {
            foreach (var attributeValue in array.Values)
            {
                if (_reader.ResolveDictionary(attributeValue) is not { } attributeDictionary)
                    return true;
                if (attributeDictionary.TryGetValue(name, out _))
                    return true;
            }

            return false;
        }

        return true;
    }

    private TableLayout? GetTableLayout() => GetTableLayout(_element);

    private TableLayout? GetTableLayout(CosDictionary table)
    {
        var rows = GetTableRows(table);
        if (rows.Count == 0)
            return null;

        var columnLastRows = new List<int>();
        var columnRowCounts = new List<long>();
        var cells = rows.Select(_ => new List<TableCellPlacement?>()).ToList();
        int? firstRowColumnCount = null;
        long? numberOfRowWithWrongColumnSpan = null;
        long? wrongColumnSpan = null;

        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            foreach (var cell in GetChildDictionaries(rows[rowIndex]).Where(child =>
                         ResolveStandardType(ReadName(child, "S")) is "TH" or "TD"))
            {
                if (!TryReadPositiveSpan(cell, "ColSpan", out var columnSpan) ||
                    !TryReadPositiveSpan(cell, "RowSpan", out var rowSpan))
                    return null;

                var columnIndex = 0;
                while (true)
                {
                    if (columnIndex + columnSpan > MaximumTableColumns)
                        return null;
                    while (columnLastRows.Count < columnIndex + columnSpan)
                    {
                        columnLastRows.Add(-1);
                        columnRowCounts.Add(0);
                    }

                    var overlapsRowSpan = Enumerable.Range(columnIndex, columnSpan)
                        .Any(index => columnLastRows[index] >= rowIndex);
                    if (!overlapsRowSpan)
                        break;
                    columnIndex++;
                }

                var lastRow = rowIndex + rowSpan - 1;
                var placement = new TableCellPlacement(cell, rowIndex, columnIndex, rowSpan, columnSpan);
                for (var coveredRow = rowIndex; coveredRow < rowIndex + rowSpan && coveredRow < cells.Count; coveredRow++)
                {
                    while (cells[coveredRow].Count < columnIndex + columnSpan)
                        cells[coveredRow].Add(null);
                    for (var coveredColumn = columnIndex; coveredColumn < columnIndex + columnSpan; coveredColumn++)
                    {
                        if (cells[coveredRow][coveredColumn] is not null)
                            return null;
                        cells[coveredRow][coveredColumn] = placement;
                    }
                }

                for (var index = columnIndex; index < columnIndex + columnSpan; index++)
                {
                    columnLastRows[index] = lastRow;
                    columnRowCounts[index] += rowSpan;
                }
            }

            var rowColumnCount = columnLastRows.FindLastIndex(lastRow => lastRow >= rowIndex) + 1;
            if (firstRowColumnCount is null)
                firstRowColumnCount = rowColumnCount;
            else if (rowColumnCount != firstRowColumnCount &&
                     numberOfRowWithWrongColumnSpan is null)
            {
                numberOfRowWithWrongColumnSpan = rowIndex;
                wrongColumnSpan = rowColumnCount;
            }
        }

        var firstColumnRowCount = columnRowCounts.Count > 0 ? columnRowCounts[0] : 0;
        var numberOfColumnWithWrongRowSpan = columnRowCounts
            .Select((rowCount, index) => (rowCount, index))
            .Where(item => item.rowCount != firstColumnRowCount)
            .Select(item => (long?) item.index)
            .FirstOrDefault();

        return new TableLayout(
            rows,
            cells,
            firstRowColumnCount,
            numberOfRowWithWrongColumnSpan,
            numberOfColumnWithWrongRowSpan,
            wrongColumnSpan);
    }

    private IReadOnlyList<CosDictionary> GetTableRows(CosDictionary table)
    {
        var rows = new List<CosDictionary>();
        var pending = new Stack<CosDictionary>();
        var children = GetChildDictionaries(table);
        for (var index = children.Count - 1; index >= 0; index--)
            pending.Push(children[index]);
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance) {table};

        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
                continue;
            var type = ResolveStandardType(ReadName(current, "S"));
            if (type == "TR")
            {
                rows.Add(current);
                continue;
            }

            if (type == "Table")
                continue;

            children = GetChildDictionaries(current);
            for (var index = children.Count - 1; index >= 0; index--)
                pending.Push(children[index]);
        }

        return rows.AsReadOnly();
    }

    private bool TryReadPositiveSpan(CosDictionary element, string name, out int span)
    {
        span = 1;
        if (!element.TryGetValue("A", out var attributesValue))
            return true;

        var attributes = _reader.ResolveReference(attributesValue);
        var dictionaries = attributes is CosArray array
            ? array.Values
            : [attributesValue];
        foreach (var attributeValue in dictionaries)
        {
            if (_reader.ResolveDictionary(attributeValue) is not { } attributeDictionary)
                return false;
            if (!attributeDictionary.TryGetValue(name, out var value))
                continue;
            if (_reader.ResolveReference(value) is not CosInteger integer ||
                integer.Value <= 0 ||
                integer.Value > MaximumTableColumns)
                return false;
            span = (int) integer.Value;
            return true;
        }

        return true;
    }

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
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance) {_element};
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!visited.Add(current))
                continue;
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
        {
            if (ReadName(dictionary, "S") is not null)
                result.Add(dictionary);
        }
        else if (resolved is CosArray array)
            foreach (var item in array.Values)
            {
                var child = _reader.ResolveDictionary(item);
                if (child is not null && ReadName(child, "S") is not null)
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
        {
            if (ReadName(dictionary, "S") is not null)
                result.Add(dictionary);
        }
        else if (resolved is CosArray array)
            foreach (var item in array.Values)
            {
                var child = _reader.ResolveDictionary(item);
                if (child is not null && ReadName(child, "S") is not null)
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
            return ReadName(dictionary, "S") is null
                ? Array.Empty<IModelObject>()
                : [new PdStructElemModelAdapter(dictionary, _reader, _roleMap, _element, _documentLanguage, _flavour)];
        if (resolved is not CosArray array)
            return Array.Empty<IModelObject>();
        var result = new List<IModelObject>();
        foreach (var item in array.Values)
        {
            var child = _reader.ResolveDictionary(item);
            if (child is not null && ReadName(child, "S") is not null)
                result.Add(new PdStructElemModelAdapter(child, _reader, _roleMap, _element, _documentLanguage, _flavour));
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
            : value is CosName name
                ? name.Text
                : null;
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

    private const int MaximumTableColumns = 10_000;

    private sealed record TableLayout(
        IReadOnlyList<CosDictionary> Rows,
        IReadOnlyList<List<TableCellPlacement?>> Cells,
        long? ColumnSpan,
        long? NumberOfRowWithWrongColumnSpan,
        long? NumberOfColumnWithWrongRowSpan,
        long? WrongColumnSpan);

    private sealed record TableCellPlacement(
        CosDictionary Element,
        int Row,
        int Column,
        int RowSpan,
        int ColumnSpan);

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

    private CosDictionary? ParentDictionary => _element.TryGetValue("P", out var parentValue)
        ? _reader.ResolveDictionary(parentValue)
        : _parent;

    private CosDictionary? NamespaceDictionary =>
        _element.TryGetValue("NS", out var namespaceValue)
            ? _reader.ResolveDictionary(namespaceValue)
            : null;

    private string? ReadNamespaceUri(CosDictionary? namespaceDictionary)
    {
        if (namespaceDictionary is null ||
            !namespaceDictionary.TryGetValue("NS", out var namespaceUriValue))
            return null;
        return _reader.ResolveReference(namespaceUriValue) is CosString text
            ? text.Text
            : null;
    }

    private CosDictionary? ReadDictionary(CosDictionary dictionary, string name) =>
        dictionary.TryGetValue(name, out var value) ? _reader.ResolveDictionary(value) : null;

    private string? ReadName(CosDictionary? dictionary, string name)
    {
        var value = ReadValue(dictionary, name);
        return value is CosName nameValue ? nameValue.Text : null;
    }

    private sealed class CosStringModelAdapterStub : GenericModelObject
    {
        public CosStringModelAdapterStub(string value) : base("CosLang") { }
    }
}