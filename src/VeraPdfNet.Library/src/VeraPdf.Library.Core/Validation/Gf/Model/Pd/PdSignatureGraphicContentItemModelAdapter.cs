using VeraPdf.Library.Accessibility;
using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.SELayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Parser;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Validation.Gf.Model.Pd;

internal sealed class PdSignatureGraphicContentItemModelAdapter : GenericModelObject, ISEGraphicContentItem
{
    private readonly PdfDocument _document;
    private readonly bool? _isSignature;
    private readonly string? _itemType;
    private readonly CosDictionary? _structureElement;
    private readonly bool _associationUnresolved;

    public PdSignatureGraphicContentItemModelAdapter(
        PdfDocument document,
        bool? isSignature,
        string? itemType,
        CosDictionary? structureElement,
        bool associationUnresolved = false) : base("SEGraphicContentItem")
    {
        _document = document;
        _isSignature = isSignature;
        _itemType = itemType;
        _structureElement = structureElement;
        _associationUnresolved = associationUnresolved;
    }

    public IReadOnlyList<string>? GetparentsTags()
    {
        var tags = new List<string>();
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var current = _structureElement;
        while (current is not null && visited.Add(current))
        {
            if (ReadName(current, "S") is { } tag)
                tags.Add(tag);
            current = ReadDictionary(current, "P");
        }

        return tags.Count == 0 ? null : tags.AsReadOnly();
    }

    public string? GetparentStructureTag() => ReadName(_structureElement, "S");
    public bool? GetisTaggedContent() => _structureElement is not null;

    public string? GetparentStructureElementObjectKey() =>
        _structureElement is null
            ? null
            : PdfStructureAssociations.GetObjectKey(_structureElement, _document.Reader);

    public string? GetparentStandardTag() =>
        PdfStructureAssociations.GetStandardStructureType(_structureElement, _document);

    public string? GetActualText() => ReadInheritedText("ActualText");
    public string? GetAlt() => ReadInheritedText("Alt");

    public bool? GetisSignature()
    {
        if (!_isSignature.HasValue)
            throw new NotSupportedException("The signature widget field type cannot be resolved.");
        if (_associationUnresolved)
            throw new NotSupportedException("The signature graphic's structure association cannot be resolved.");
        return _isSignature;
    }

    public bool? GetisArtifact() => _structureElement is null
        ? false
        : PdfStructureAssociations.IsContainedInArtifact(_structureElement, _document);

    public string? GetitemType() => _itemType;
    public bool? GetisFormula() => IsContainedInStandardType("Formula");
    public bool? GetisFigure() => IsContainedInStandardType("Figure");

    private string? ReadInheritedText(string key)
    {
        if (_associationUnresolved)
            throw new NotSupportedException("The signature graphic's structure association cannot be resolved.");

        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var current = _structureElement;
        while (current is not null && visited.Add(current))
        {
            if (current.TryGetValue(key, out var value))
            {
                if (_document.Reader.ResolveReference(value) is CosString text)
                    return text.Text;
                throw new NotSupportedException($"The structure element's {key} value cannot be resolved.");
            }

            current = ReadDictionary(current, "P");
        }

        return null;
    }

    private bool? IsContainedInStandardType(string standardType)
    {
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var current = _structureElement;
        while (current is not null)
        {
            if (!visited.Add(current))
                return null;
            if (PdfStructureAssociations.GetStandardStructureType(current, _document) == standardType)
                return true;
            current = ReadDictionary(current, "P");
        }

        return false;
    }

    private string? ReadName(CosDictionary? dictionary, string key) =>
        dictionary is not null &&
        dictionary.TryGetValue(key, out var value) &&
        _document.Reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;

    private CosDictionary? ReadDictionary(CosDictionary dictionary, string key) =>
        dictionary.TryGetValue(key, out var value)
            ? _document.Reader.ResolveDictionary(value)
            : null;
}

internal static class PdfSignatureAppearanceGraphicContexts
{
    private const int MaximumContentOperators = 100_000;
    private const int MaximumFormDepth = 256;
    private const int MaximumStructureTreeNodes = 100_000;

    public static IReadOnlyList<IModelObject> CreateContexts(PdfDocument document)
    {
        var scanner = new Scanner(document);
        return scanner.CreateContexts();
    }

    private sealed class Scanner
    {
        private readonly PdfDocument _document;

        private readonly Dictionary<CosDictionary, Dictionary<long, MarkedContentOwner>> _owners =
            new(ReferenceEqualityComparer.Instance);

        private readonly List<IModelObject> _contexts = [];

        private readonly HashSet<CosDictionary> _activeForms =
            new(ReferenceEqualityComparer.Instance);

        private int _operatorCount;
        private bool _structureTreeUnresolved;

        public Scanner(PdfDocument document)
        {
            _document = document;
            ReadStructureOwners();
        }

        public IReadOnlyList<IModelObject> CreateContexts()
        {
            foreach (var page in _document.Pages)
            {
                IReadOnlyList<PdfAnnotation> annotations;
                try
                {
                    annotations = page.GetAnnotations(_document);
                }
                catch (Exception exception) when (
                    exception is IOException or ArgumentException or FormatException or InvalidOperationException)
                {
                    AddUnknown(null);
                    continue;
                }

                foreach (var annotation in annotations)
                {
                    bool? isSignature;
                    try
                    {
                        if (annotation.GetName("Subtype") != "Widget")
                            continue;
                        isSignature = IsSignatureWidget(annotation.Dictionary);
                    }
                    catch (Exception exception) when (
                        exception is IOException or ArgumentException or FormatException or InvalidOperationException)
                    {
                        AddUnknown(null);
                        continue;
                    }

                    if (isSignature == false)
                        continue;

                    var widget = PdAnnotModelAdapter.CreateForParserValue(annotation, _document);
                    foreach (var appearance in widget.GetLinkedObjects("appearance"))
                    {
                        if (appearance is not PdXFormModelAdapter form ||
                            form.IsUnresolvedAppearance ||
                            form.Stream is null)
                        {
                            AddUnknown(isSignature);
                            continue;
                        }

                        if (!ScanForm(form.Stream, form.InheritedResources, isSignature, 0))
                            AddUnknown(isSignature);
                    }
                }
            }

            if (_contexts.Count == 0)
            {
                _contexts.Add(new PdSignatureGraphicContentItemModelAdapter(
                    _document,
                    false,
                    null,
                    null));
            }

            return _contexts.AsReadOnly();
        }

        private bool? IsSignatureWidget(CosDictionary widget)
        {
            var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
            var current = widget;
            while (visited.Add(current))
            {
                if (current.TryGetValue("FT", out var fieldType))
                {
                    return _document.Reader.ResolveReference(fieldType) is CosName name
                        ? name.Text == "Sig"
                        : null;
                }

                if (!current.TryGetValue("Parent", out var parentValue))
                    return false;
                if (_document.Reader.ResolveDictionary(parentValue) is not { } parent)
                    return null;
                current = parent;
            }

            return null;
        }

        private bool ScanForm(
            CosStream stream,
            CosDictionary? inheritedResources,
            bool? isSignature,
            int depth)
        {
            if (depth >= MaximumFormDepth || !_activeForms.Add(stream.Dictionary))
                return false;

            try
            {
                var resources = GetFormResources(stream.Dictionary, inheritedResources);
                if (resources.Unresolved)
                    return false;

                var operators = new PdfContentStream(stream).GetOperators();
                var markedContent = new List<MarkedContentScope>();
                var hasCurrentPath = false;
                foreach (var contentOperator in operators)
                {
                    if (++_operatorCount > MaximumContentOperators)
                        return false;

                    if (contentOperator.Name is "BMC" or "BDC")
                    {
                        markedContent.Add(contentOperator.Name == "BDC"
                            ? ReadMarkedContentScope(contentOperator, resources.Dictionary)
                            : new MarkedContentScope(null, false));
                        continue;
                    }

                    if (contentOperator.Name == "EMC")
                    {
                        if (markedContent.Count == 0)
                            return false;
                        markedContent.RemoveAt(markedContent.Count - 1);
                        continue;
                    }

                    var scope = markedContent.LastOrDefault(value => value.Mcid.HasValue || value.Unresolved);
                    switch (contentOperator.Name)
                    {
                        case "BI":
                            AddGraphic(stream.Dictionary, isSignature, "image", scope);
                            break;
                        case "Tj":
                        case "TJ":
                        case "'":
                        case "\"":
                            if (HasTextPayload(contentOperator))
                                AddGraphic(stream.Dictionary, isSignature, "text", scope);
                            break;
                        case "m":
                        case "l":
                        case "c":
                        case "v":
                        case "y":
                        case "re":
                            hasCurrentPath = true;
                            break;
                        case "S":
                        case "s":
                        case "f":
                        case "F":
                        case "f*":
                        case "B":
                        case "B*":
                        case "b":
                        case "b*":
                            if (hasCurrentPath)
                                AddGraphic(stream.Dictionary, isSignature, "lineart", scope);
                            hasCurrentPath = false;
                            break;
                        case "n":
                            hasCurrentPath = false;
                            break;
                        case "sh":
                            AddGraphic(stream.Dictionary, isSignature, "shading", scope);
                            break;
                        case "Do":
                            if (!ScanXObject(
                                    contentOperator,
                                    stream.Dictionary,
                                    resources.Dictionary,
                                    isSignature,
                                    scope,
                                    depth))
                                return false;
                            break;
                    }
                }

                return markedContent.Count == 0;
            }
            catch (Exception exception) when (
                exception is IOException or ArgumentException or FormatException or InvalidOperationException)
            {
                return false;
            }
            finally
            {
                _activeForms.Remove(stream.Dictionary);
            }
        }

        private bool ScanXObject(
            PdfContentOperator contentOperator,
            CosDictionary containingForm,
            CosDictionary? resources,
            bool? isSignature,
            MarkedContentScope? scope,
            int depth)
        {
            if (contentOperator.Operands.Count == 0 ||
                GetOperandName(contentOperator.Operands[^1]) is not { } name ||
                resources is null ||
                !resources.TryGetValue("XObject", out var xObjectsValue) ||
                _document.Reader.ResolveDictionary(xObjectsValue) is not { } xObjects ||
                !xObjects.TryGetValue(name, out var xObjectValue) ||
                _document.Reader.ResolveReference(xObjectValue) is not CosStream xObject)
                return false;

            var subtype = xObject.Dictionary.TryGetValue("Subtype", out var subtypeValue) &&
                          _document.Reader.ResolveReference(subtypeValue) is CosName subtypeName
                ? subtypeName.Text
                : null;
            if (subtype == "Image")
            {
                AddGraphic(containingForm, isSignature, "image", scope);
                return true;
            }

            if (subtype != "Form")
                return false;

            var formResources = GetFormResources(xObject.Dictionary, resources);
            return !formResources.Unresolved &&
                   ScanForm(xObject, formResources.Dictionary, isSignature, depth + 1);
        }

        private (CosDictionary? Dictionary, bool Unresolved) GetFormResources(
            CosDictionary form,
            CosDictionary? inheritedResources)
        {
            if (!form.TryGetValue("Resources", out var value))
                return (inheritedResources, false);

            var resources = _document.Reader.ResolveDictionary(value);
            return resources is null ? (null, true) : (resources, false);
        }

        private MarkedContentScope ReadMarkedContentScope(
            PdfContentOperator contentOperator,
            CosDictionary? resources)
        {
            if (contentOperator.Operands.Count < 2)
                return new MarkedContentScope(null, true);

            var propertyOperand = contentOperator.Operands[^1];
            var properties = propertyOperand.Value;
            if (GetOperandName(propertyOperand) is { } propertyName)
            {
                if (resources is null ||
                    !resources.TryGetValue("Properties", out var propertiesValue) ||
                    _document.Reader.ResolveDictionary(propertiesValue) is not { } propertyDictionary ||
                    !propertyDictionary.TryGetValue(propertyName, out var namedProperties))
                    return new MarkedContentScope(null, true);
                properties = _document.Reader.ResolveReference(namedProperties);
            }

            if (properties is not CosDictionary dictionary)
                return new MarkedContentScope(null, true);
            if (!dictionary.TryGetValue("MCID", out var mcidValue))
                return new MarkedContentScope(null, false);
            return _document.Reader.ResolveReference(mcidValue) is CosInteger integer &&
                   integer.Value >= 0
                ? new MarkedContentScope(integer.Value, false)
                : new MarkedContentScope(null, true);
        }

        private static string? GetOperandName(PdfContentOperand operand) =>
            operand.Value is CosName name
                ? name.Text
                : operand.Type == PdfTokenType.Name
                    ? operand.Text
                    : null;

        private bool HasTextPayload(PdfContentOperator contentOperator)
        {
            if (contentOperator.Operands.Count == 0)
                return false;

            var operand = contentOperator.Operands[^1];
            if (contentOperator.Name == "TJ")
            {
                if (operand.Value is not CosArray strings)
                    return false;
                return strings.Values.Any(value =>
                    _document.Reader.ResolveReference(value) is CosString {Text.Length: > 0});
            }

            return operand.Text is {Length: > 0};
        }

        private void AddGraphic(
            CosDictionary form,
            bool? isSignature,
            string itemType,
            MarkedContentScope? scope)
        {
            if (scope?.Unresolved == true)
            {
                AddUnknown(isSignature);
                return;
            }

            var owner = FindOwner(form, scope?.Mcid, out var unresolved);
            _contexts.Add(new PdSignatureGraphicContentItemModelAdapter(
                _document,
                isSignature,
                itemType,
                owner,
                unresolved));
        }

        private void AddUnknown(bool? isSignature) =>
            _contexts.Add(new PdSignatureGraphicContentItemModelAdapter(
                _document,
                isSignature,
                null,
                null,
                associationUnresolved: true));

        private CosDictionary? FindOwner(
            CosDictionary form,
            long? mcid,
            out bool unresolved)
        {
            unresolved = false;
            if (mcid is null)
                return null;

            if (_owners.TryGetValue(form, out var entries) &&
                entries.TryGetValue(mcid.Value, out var owner))
            {
                if (owner.Ambiguous)
                {
                    unresolved = true;
                    return null;
                }

                return owner.Element;
            }

            unresolved = _structureTreeUnresolved;
            return null;
        }

        private void ReadStructureOwners()
        {
            try
            {
                if (_document.Catalog.Structure(_document) is not { } structure ||
                    !structure.Dictionary.TryGetValue("K", out var kidsValue))
                    return;

                var activeArrays = new HashSet<CosArray>(ReferenceEqualityComparer.Instance);
                var activeElements = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
                var nodeCount = 0;
                VisitStructureValue(kidsValue, null, activeArrays, activeElements, ref nodeCount, 0);
            }
            catch (Exception exception) when (
                exception is IOException or ArgumentException or FormatException or InvalidOperationException)
            {
                _structureTreeUnresolved = true;
            }
        }

        private void VisitStructureValue(
            CosValue? value,
            CosDictionary? parentElement,
            HashSet<CosArray> activeArrays,
            HashSet<CosDictionary> activeElements,
            ref int nodeCount,
            int depth)
        {
            if (depth >= MaximumFormDepth || ++nodeCount > MaximumStructureTreeNodes)
            {
                _structureTreeUnresolved = true;
                return;
            }

            var resolved = value is null ? null : _document.Reader.ResolveReference(value);
            if (resolved is CosArray array)
            {
                if (!activeArrays.Add(array))
                {
                    _structureTreeUnresolved = true;
                    return;
                }

                foreach (var child in array.Values)
                    VisitStructureValue(child, parentElement, activeArrays, activeElements, ref nodeCount, depth + 1);
                activeArrays.Remove(array);
                return;
            }

            if (resolved is not CosDictionary dictionary)
                return;

            if (dictionary.TryGetValue("S", out _))
            {
                if (!activeElements.Add(dictionary))
                {
                    _structureTreeUnresolved = true;
                    return;
                }

                if (dictionary.TryGetValue("K", out var children))
                    VisitStructureValue(children, dictionary, activeArrays, activeElements, ref nodeCount, depth + 1);
                activeElements.Remove(dictionary);
                return;
            }

            if (parentElement is null ||
                !dictionary.TryGetValue("Stm", out var streamValue))
                return;
            if (_document.Reader.ResolveReference(streamValue) is not CosStream stream)
            {
                _structureTreeUnresolved = true;
                return;
            }

            if (!dictionary.TryGetValue("MCID", out var mcidValue) ||
                _document.Reader.ResolveReference(mcidValue) is not CosInteger mcid ||
                mcid.Value < 0)
            {
                _structureTreeUnresolved = true;
                return;
            }

            if (!_owners.TryGetValue(stream.Dictionary, out var entries))
            {
                entries = [];
                _owners.Add(stream.Dictionary, entries);
            }

            if (!entries.TryGetValue(mcid.Value, out var currentOwner))
            {
                entries.Add(mcid.Value, new MarkedContentOwner(parentElement, false));
            }
            else if (!ReferenceEquals(currentOwner.Element, parentElement))
            {
                entries[mcid.Value] = new MarkedContentOwner(null, true);
            }
        }

        private sealed record MarkedContentOwner(CosDictionary? Element, bool Ambiguous);

        private sealed record MarkedContentScope(long? Mcid, bool Unresolved);
    }
}