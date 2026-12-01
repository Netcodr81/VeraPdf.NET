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
            document.Catalog.Structure(document) is not { } structure ||
            !structure.Dictionary.TryGetValue("ParentTree", out var parentTreeValue) ||
            document.Reader.ResolveDictionary(parentTreeValue) is not { } parentTree)
            return null;

        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<CosDictionary>();
        pending.Push(parentTree);
        while (pending.TryPop(out var node))
        {
            if (!visited.Add(node))
                continue;

            if (node.TryGetValue("Nums", out var numsValue) &&
                document.Reader.ResolveReference(numsValue) is CosArray nums)
            {
                for (var index = 0; index + 1 < nums.Values.Count; index += 2)
                {
                    if (document.Reader.ResolveReference(nums.Values[index]) is not CosInteger key ||
                        key.Value != parentKey)
                        continue;

                    var value = nums.Values[index + 1];
                    var element = document.Reader.ResolveDictionary(value);
                    if (element is not null && element.TryGetValue("S", out _))
                        return element;
                    return null;
                }
            }

            if (node.TryGetValue("Kids", out var kidsValue) &&
                document.Reader.ResolveReference(kidsValue) is CosArray kids)
            {
                for (var index = kids.Values.Count - 1; index >= 0; index--)
                    if (document.Reader.ResolveDictionary(kids.Values[index]) is { } child)
                        pending.Push(child);
            }
        }

        return null;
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
        if (parentElement is null || !parentElement.TryGetValue("K", out var kidsValue))
            return false;

        var pending = new Stack<CosValue>();
        var visitedDictionaries = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        var visitedArrays = new HashSet<CosArray>(ReferenceEqualityComparer.Instance);
        pending.Push(kidsValue);
        while (pending.TryPop(out var value))
        {
            value = document.Reader.ResolveReference(value) ?? value;
            if (value is CosArray array)
            {
                if (!visitedArrays.Add(array))
                    continue;
                foreach (var child in array.Values)
                    pending.Push(child);
                continue;
            }

            if (value is not CosDictionary dictionary || !visitedDictionaries.Add(dictionary) ||
                !dictionary.TryGetValue("Type", out var typeValue) ||
                document.Reader.ResolveReference(typeValue) is not CosName {Text: "OBJR"})
                continue;

            if (!dictionary.TryGetValue("Obj", out var objectValue))
                continue;
            if (objectValue is CosIndirectReference objectReference &&
                objectReference.ObjectNumber == annotationKey.Value.ObjectNumber &&
                objectReference.Generation == annotationKey.Value.Generation)
                return true;
        }

        return false;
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

    public static string? GetAlternateText(CosDictionary? element, PdfDocument document)
    {
        if (element is null || !element.TryGetValue("Alt", out var value))
            return null;
        return document.Reader.ResolveReference(value) is CosString text ? text.Text : null;
    }
}