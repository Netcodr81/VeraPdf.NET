using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Parser;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Accessibility;

internal static class PdfPageStructureConsistency
{
    private const int MaximumContentOperators = 100_000;

    public static bool? HasConsistentParentTreeMcids(PdfPage page, PdfDocument document)
    {
        var resources = page.GetResources(document)?.Dictionary;
        var markedContentIds = ReadMarkedContentIds(
            page.GetContents(document), resources, document, out var hasDuplicateIds);
        if (markedContentIds is null)
            return null;
        if (hasDuplicateIds)
            return false;

        return HasConsistentParentTreeMcids(
            page.Dictionary,
            markedContentIds,
            page,
            null,
            document);
    }

    public static bool? HasConsistentParentTreeMcids(
        CosStream formStream,
        PdfDocument document,
        CosDictionary? inheritedResources = null)
    {
        var form = formStream.Dictionary;
        var resources = form.TryGetValue("Resources", out var resourcesValue)
            ? document.Reader.ResolveDictionary(resourcesValue)
            : inheritedResources;
        if (form.TryGetValue("Resources", out _) && resources is null)
            return null;

        var markedContentIds = ReadMarkedContentIds(
            [new PdfContentStream(formStream)],
            resources,
            document,
            out var hasDuplicateIds);
        if (markedContentIds is null)
            return null;
        if (hasDuplicateIds)
            return false;

        return HasConsistentParentTreeMcids(
            form,
            markedContentIds,
            null,
            formStream,
            document);
    }

    private static bool? HasConsistentParentTreeMcids(
        CosDictionary contentDictionary,
        HashSet<long> markedContentIds,
        PdfPage? page,
        CosStream? formStream,
        PdfDocument document)
    {
        if (!contentDictionary.TryGetValue("StructParents", out var parentKeyValue))
            return markedContentIds.Count == 0;
        if (document.Reader.ResolveReference(parentKeyValue) is not CosInteger parentKey ||
            parentKey.Value < 0 ||
            document.Catalog.Structure(document) is not { } structure ||
            !structure.Dictionary.TryGetValue("ParentTree", out var parentTreeValue) ||
            document.Reader.ResolveDictionary(parentTreeValue) is not { } parentTree ||
            !TryGetNumberTreeValue(parentTree, parentKey.Value, document, out var value) ||
            value is null ||
            document.Reader.ResolveReference(value) is not CosArray parentArray)
            return false;

        foreach (var markedContentId in markedContentIds)
        {
            if (markedContentId < 0 || markedContentId >= parentArray.Values.Count)
                return false;
            var parentValue = parentArray.Values[(int) markedContentId];
            var parentElement = parentValue is null
                ? null
                : document.Reader.ResolveDictionary(parentValue);
            if (parentElement is null ||
                !HasMatchingMarkedContentKid(parentElement, markedContentId, page, formStream, document))
                return false;
        }

        for (var index = 0; index < parentArray.Values.Count; index++)
        {
            var entryValue = parentArray.Values[index];
            if (entryValue is null)
                return false;
            var parentValue = document.Reader.ResolveReference(entryValue);
            if (parentValue is CosNull)
                continue;
            if (parentValue is null ||
                !markedContentIds.Contains(index) ||
                document.Reader.ResolveDictionary(parentValue) is not { } parentElement ||
                !HasMatchingMarkedContentKid(parentElement, index, page, formStream, document))
                return false;
        }

        return true;
    }

    private static HashSet<long>? ReadMarkedContentIds(
        IEnumerable<PdfContentStream> contentStreams,
        CosDictionary? resources,
        PdfDocument document,
        out bool hasDuplicateIds)
    {
        hasDuplicateIds = false;
        var result = new HashSet<long>();
        var operatorCount = 0;
        foreach (var stream in contentStreams)
        {
            IReadOnlyList<PdfContentOperator> operators;
            try
            {
                operators = stream.GetOperators();
            }
            catch (Exception exception) when (
                exception is IOException or ArgumentException or FormatException)
            {
                return null;
            }

            foreach (var contentOperator in operators)
            {
                if (++operatorCount > MaximumContentOperators)
                    return null;
                if (contentOperator.Name != "BDC")
                    continue;
                if (contentOperator.Operands.Count < 2)
                    return null;

                var propertyOperand = contentOperator.Operands[1];
                var properties = propertyOperand.Value is { } propertyValue
                    ? document.Reader.ResolveDictionary(propertyValue)
                    : null;
                if (properties is null &&
                    propertyOperand.Type == PdfTokenType.Name &&
                    propertyOperand.Text is { } propertyName &&
                    resources is not null &&
                    resources.TryGetValue("Properties", out var propertyResourcesValue) &&
                    document.Reader.ResolveDictionary(propertyResourcesValue) is { } propertyResources &&
                    propertyResources.TryGetValue(propertyName, out var namedPropertiesValue))
                    properties = document.Reader.ResolveDictionary(namedPropertiesValue);

                if (properties is null)
                    return null;
                if (!properties.TryGetValue("MCID", out var mcidValue))
                    continue;

                if (document.Reader.ResolveReference(mcidValue) is not CosInteger mcid || mcid.Value < 0)
                    return null;
                if (!result.Add(mcid.Value))
                    hasDuplicateIds = true;
            }
        }

        return result;
    }

    private static bool TryGetNumberTreeValue(
        CosDictionary root,
        long key,
        PdfDocument document,
        out CosValue? value)
    {
        value = null;
        var matches = new List<CosValue>();
        var pending = new Stack<CosDictionary>();
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (!visited.Add(node))
                return false;

            if (node.TryGetValue("Nums", out var numsValue))
            {
                if (node.TryGetValue("Kids", out _) ||
                    document.Reader.ResolveReference(numsValue) is not CosArray nums ||
                    nums.Values.Count % 2 != 0)
                    return false;
                for (var index = 0; index < nums.Values.Count; index += 2)
                {
                    if (document.Reader.ResolveReference(nums.Values[index]) is not CosInteger number)
                        return false;
                    if (number.Value == key)
                        matches.Add(nums.Values[index + 1]);
                }
            }

            if (node.TryGetValue("Kids", out var kidsValue))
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

        if (matches.Count != 1)
            return false;
        value = matches[0];
        return true;
    }

    private static bool HasMatchingMarkedContentKid(
        CosDictionary parentElement,
        long markedContentId,
        PdfPage? page,
        CosStream? formStream,
        PdfDocument document)
    {
        if (!parentElement.TryGetValue("S", out var structureTypeValue) ||
            document.Reader.ResolveReference(structureTypeValue) is not CosName ||
            !parentElement.TryGetValue("K", out var kidsValue))
            return false;

        var pending = new Stack<CosValue>();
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

            if (value is CosInteger integer)
            {
                if (formStream is null &&
                    page is not null &&
                    integer.Value == markedContentId &&
                    StructureElementBelongsToPage(parentElement, page.Dictionary, document))
                    return true;
                continue;
            }

            if (value is not CosDictionary markedContentReference)
                continue;
            if (markedContentReference.TryGetValue("Type", out var typeValue) &&
                document.Reader.ResolveReference(typeValue) is not CosName {Text: "MCR"})
                continue;
            if (!markedContentReference.TryGetValue("MCID", out var mcidValue) ||
                document.Reader.ResolveReference(mcidValue) is not CosInteger referencedId ||
                referencedId.Value != markedContentId)
                continue;
            if (formStream is not null)
            {
                if (!markedContentReference.TryGetValue("Stm", out var streamValue) ||
                    document.Reader.ResolveReference(streamValue) is not CosStream referencedStream ||
                    !ReferenceEquals(referencedStream, formStream))
                    continue;
            }
            else if (page is not null &&
                     (markedContentReference.TryGetValue("Pg", out var pageValue)
                         ? !ReferenceEquals(document.Reader.ResolveDictionary(pageValue), page.Dictionary)
                         : !StructureElementBelongsToPage(parentElement, page.Dictionary, document)))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool StructureElementBelongsToPage(
        CosDictionary element,
        CosDictionary page,
        PdfDocument document)
    {
        var visited = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        CosDictionary? current = element;
        while (current is not null)
        {
            if (!visited.Add(current))
                return false;
            if (current.TryGetValue("Pg", out var pageValue) &&
                !ReferenceEquals(document.Reader.ResolveDictionary(pageValue), page))
                return false;
            current = current.TryGetValue("P", out var parentValue)
                ? document.Reader.ResolveDictionary(parentValue)
                : null;
        }

        return true;
    }
}