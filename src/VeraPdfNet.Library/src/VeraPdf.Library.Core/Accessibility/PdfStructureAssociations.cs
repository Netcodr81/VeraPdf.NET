using VeraPdf.Parser.Cos;
using VeraPdf.Parser;
using VeraPdf.Parser.Pd;
using VeraPdf.Library.Validation.Gf.Model.Pd;

namespace VeraPdf.Library.Accessibility;

internal static class PdfStructureAssociations
{
    public static CosDictionary? GetParentElement(PdfAnnotation annotation, PdfDocument document)
    {
        if (annotation.GetInteger("StructParent") is not { } parentKey ||
            parentKey < 0 ||
            document.Catalog.Structure(document) is not { } structure ||
            !structure.Dictionary.TryGetValue("ParentTree", out var parentTreeValue) ||
            document.Reader.ResolveDictionary(parentTreeValue) is not { } parentTree)
            return null;

        if (!TryGetParentTreeValue(parentTree, parentKey, document, out var value))
            return null;
        var element = value is null ? null : document.Reader.ResolveDictionary(value);
        return element is not null &&
               element.TryGetValue("S", out var structureType) &&
               document.Reader.ResolveReference(structureType) is CosName
            ? element
            : null;
    }

    private static bool TryGetParentTreeValue(
        CosDictionary root,
        long key,
        PdfDocument document,
        out CosValue? value)
    {
        value = null;
        var matches = new List<CosValue?>();
        var seenKeys = new HashSet<long>();
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<CosDictionary>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (!visited.Add(node))
                return false;

            var hasNumbers = node.TryGetValue("Nums", out var numsValue);
            var hasKids = node.TryGetValue("Kids", out var kidsValue);
            if (hasNumbers == hasKids)
                return false;

            if (hasNumbers)
            {
                if (document.Reader.ResolveReference(numsValue) is not CosArray nums ||
                    nums.Values.Count % 2 != 0)
                    return false;

                long? previousKey = null;
                for (var index = 0; index < nums.Values.Count; index += 2)
                {
                    if (document.Reader.ResolveReference(nums.Values[index]) is not CosInteger number ||
                        number.Value < 0 ||
                        previousKey is { } previous && number.Value <= previous ||
                        !seenKeys.Add(number.Value))
                        return false;
                    previousKey = number.Value;

                    if (number.Value == key)
                        matches.Add(nums.Values[index + 1]);
                }
            }

            if (hasKids)
            {
                if (document.Reader.ResolveReference(kidsValue) is not CosArray kids)
                    return false;
                for (var index = kids.Values.Count - 1; index >= 0; index--)
                {
                    if (document.Reader.ResolveDictionary(kids.Values[index]) is not { } child)
                        return false;
                    pending.Push(child);
                }
            }
        }

        if (matches.Count > 1)
            return false;
        if (matches.Count == 1)
            value = matches[0];
        return true;
    }

    public static string? GetObjectKey(CosDictionary element, PdfDocument document)
        => GetObjectKey(element, document.Reader);

    public static string? GetObjectKey(CosDictionary element, PdfDocumentReader reader)
    {
        var key = FindObjectKey(element, reader);
        return key is { } objectKey ? $"{objectKey.ObjectNumber} {objectKey.Generation} R" : null;
    }

    public static bool? HasMatchingObjectReference(
        PdfAnnotation annotation,
        CosDictionary? parentElement,
        PdfDocument document)
    {
        var annotationKey = FindObjectKey(annotation.Dictionary, document.Reader);
        if (annotationKey is null)
            return null;
        if (parentElement is null ||
            document.Catalog.Structure(document) is not { } structure ||
            !structure.Dictionary.TryGetValue("K", out var rootKids))
            return false;
        var pageAnnotations = GetPageAnnotations(document);
        if (pageAnnotations is null)
            return null;

        var pending = new Stack<(CosValue? Value, CosDictionary? Owner, CosArray? ExitArray, CosDictionary? ExitElement)>();
        var activeArrays = new HashSet<CosArray>(ReferenceEqualityComparer.Instance);
        var activeElements = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var objectReferences = new HashSet<string>(StringComparer.Ordinal);
        var matches = 0;
        CosDictionary? matchingOwner = null;
        pending.Push((rootKids, null, null, null));
        while (pending.TryPop(out var item))
        {
            if (item.ExitArray is { } exitArray)
            {
                activeArrays.Remove(exitArray);
                continue;
            }

            if (item.ExitElement is { } exitElement)
            {
                activeElements.Remove(exitElement);
                continue;
            }

            if (item.Value is not { } value)
                continue;
            value = document.Reader.ResolveReference(value) ?? value;
            if (value is CosArray array)
            {
                if (!activeArrays.Add(array))
                    return null;
                pending.Push((null, item.Owner, array, null));
                for (var index = array.Values.Count - 1; index >= 0; index--)
                    pending.Push((array.Values[index], item.Owner, null, null));
                continue;
            }

            if (value is CosInteger)
                continue;
            if (value is not CosDictionary dictionary)
                return null;

            var type = dictionary.TryGetValue("Type", out var typeValue) &&
                       document.Reader.ResolveReference(typeValue) is CosName typeName
                ? typeName.Text
                : null;
            if (type == "OBJR")
            {
                if (!dictionary.TryGetValue("Obj", out var objectValue) ||
                    objectValue is not CosIndirectReference objectReference ||
                    document.Reader.ResolveDictionary(objectReference) is not { } referencedAnnotation)
                    return null;
                if (!pageAnnotations.Contains(referencedAnnotation))
                    return false;

                var objectKey = $"{objectReference.ObjectNumber} {objectReference.Generation}";
                if (!objectReferences.Add(objectKey))
                    return false;
                if (objectReference.ObjectNumber != annotationKey.Value.ObjectNumber ||
                    objectReference.Generation != annotationKey.Value.Generation)
                    continue;

                if (++matches > 1)
                    return false;
                matchingOwner = item.Owner;
                continue;
            }

            if (type == "MCR" || dictionary.TryGetValue("MCID", out _))
                continue;

            if (!dictionary.TryGetValue("S", out _) || !activeElements.Add(dictionary))
                return null;
            pending.Push((null, item.Owner, null, dictionary));
            if (dictionary.TryGetValue("K", out var childKids))
                pending.Push((childKids, dictionary, null, null));
        }

        return matches == 1 && ReferenceEquals(matchingOwner, parentElement);
    }

    private static HashSet<CosDictionary>? GetPageAnnotations(PdfDocument document)
    {
        var annotations = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        foreach (var page in document.Pages)
        {
            if (!page.Dictionary.TryGetValue("Annots", out var annotationsValue))
                continue;
            if (document.Reader.ResolveReference(annotationsValue) is not CosArray annotationArray)
                return null;

            foreach (var annotationValue in annotationArray.Values)
            {
                if (document.Reader.ResolveDictionary(annotationValue) is not { } annotation)
                    return null;
                annotations.Add(annotation);
            }
        }

        return annotations;
    }

    private static CosKey? FindObjectKey(CosDictionary dictionary, PdfDocumentReader reader)
    {
        foreach (var key in reader.Keys)
        {
            if (reader.Resolve(key) is CosIndirectObject indirect &&
                ReferenceEquals(indirect.Value, dictionary))
                return key;
        }

        return null;
    }

    public static string? GetStructureType(CosDictionary? element, PdfDocument document)
    {
        if (element is null || !element.TryGetValue("S", out var value))
            return null;
        return document.Reader.ResolveReference(value) is CosName name ? name.Text : null;
    }

    public static string? GetStandardStructureType(CosDictionary? element, PdfDocument document)
    {
        if (element is null)
            return null;
        var roleMap = document.Catalog.Structure(document) is { } structure &&
                      structure.Dictionary.TryGetValue("RoleMap", out var roleMapValue)
            ? document.Reader.ResolveDictionary(roleMapValue)
            : null;
        return PdStructElemModelAdapter.FromParserValue(element, document.Reader, roleMap)
            is PdStructElemModelAdapter adapter
            ? adapter.GetstandardType()
            : null;
    }

    public static bool? IsContainedInArtifact(CosDictionary element, PdfDocument document)
    {
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var current = element;
        var unresolvedType = false;
        while (true)
        {
            if (!visited.Add(current))
                return null;

            var rawType = GetStructureType(current, document);
            if (rawType is null)
                return null;
            var standardType = GetStandardStructureType(current, document);
            if (standardType == "Artifact")
                return true;
            unresolvedType |= standardType is null;

            if (!current.TryGetValue("P", out var parentValue))
                return unresolvedType ? null : false;
            if (document.Reader.ResolveDictionary(parentValue) is not { } parent)
                return null;
            if (GetStructureType(parent, document) is null)
            {
                if (parent.TryGetValue("Type", out var parentTypeValue) &&
                    document.Reader.ResolveReference(parentTypeValue) is CosName {Text: "StructTreeRoot"})
                    return unresolvedType ? null : false;
                return null;
            }

            current = parent;
        }
    }

    public static string? GetAlternateText(CosDictionary? element, PdfDocument document)
    {
        if (element is null || !element.TryGetValue("Alt", out var value))
            return null;
        return document.Reader.ResolveReference(value) is CosString text ? text.Text : null;
    }
}