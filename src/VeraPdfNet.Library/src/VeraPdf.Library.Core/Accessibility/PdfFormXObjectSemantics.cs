using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Parser;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Accessibility;

internal static class PdfFormXObjectSemantics
{
    private const int MaximumContentOperators = 100_000;
    private const int MaximumFormDepth = 256;

    public static bool? HasUniqueSemanticParent(
        CosDictionary form,
        CosStream formStream,
        PdfDocument document)
    {
        var hasMarkedContentId = HasMarkedContentId(form, formStream, document);
        if (hasMarkedContentId is null)
            return null;
        if (hasMarkedContentId == false)
            return true;

        var invocationCount = 0;
        var operatorCount = 0;
        var activeForms = new HashSet<CosDictionary>(ReferenceEqualityComparer.Instance);
        foreach (var page in document.Pages)
        {
            var resources = page.GetResources(document)?.Dictionary;
            foreach (var content in page.GetContents(document))
            {
                var result = CountInvocations(
                    content,
                    resources,
                    form,
                    document,
                    activeForms,
                    ref invocationCount,
                    ref operatorCount,
                    0);
                if (result is null || result == false)
                    return result;
            }
        }

        return true;
    }

    private static bool? HasMarkedContentId(CosDictionary form, CosStream stream, PdfDocument document)
    {
        var operators = TryGetOperators(new PdfContentStream(stream));
        if (operators is null)
            return null;

        CosDictionary? resources = null;
        if (form.TryGetValue("Resources", out var resourcesValue))
        {
            resources = document.Reader.ResolveDictionary(resourcesValue);
            if (resources is null)
                return null;
        }

        var uncertain = false;
        foreach (var contentOperator in operators)
        {
            if (contentOperator.Name != "BDC")
                continue;
            if (contentOperator.Operands.Count < 2)
            {
                uncertain = true;
                continue;
            }

            var properties = contentOperator.Operands[1].Value as CosDictionary;
            if (properties is null &&
                contentOperator.Operands[1].Type == PdfTokenType.Name &&
                contentOperator.Operands[1].Text is { } propertyName)
            {
                if (resources is null ||
                    !resources.TryGetValue("Properties", out var propertyResourcesValue) ||
                    document.Reader.ResolveDictionary(propertyResourcesValue) is not { } propertyResources ||
                    !propertyResources.TryGetValue(propertyName, out var namedPropertiesValue) ||
                    document.Reader.ResolveDictionary(namedPropertiesValue) is not { } namedProperties)
                {
                    uncertain = true;
                    continue;
                }

                properties = namedProperties;
            }

            if (properties is null || !properties.TryGetValue("MCID", out var mcidValue))
                continue;
            if (document.Reader.ResolveReference(mcidValue) is CosInteger)
                return true;
            uncertain = true;
        }

        return uncertain ? null : false;
    }

    private static bool? CountInvocations(
        PdfContentStream content,
        CosDictionary? resources,
        CosDictionary targetForm,
        PdfDocument document,
        HashSet<CosDictionary> activeForms,
        ref int invocationCount,
        ref int operatorCount,
        int depth)
    {
        if (depth > MaximumFormDepth)
            return null;

        var operators = TryGetOperators(content);
        if (operators is null)
            return null;

        foreach (var contentOperator in operators)
        {
            if (++operatorCount > MaximumContentOperators)
                return null;
            if (contentOperator.Name != "Do")
                continue;
            if (contentOperator.Operands.Count == 0 ||
                contentOperator.Operands[0].Type != PdfTokenType.Name ||
                contentOperator.Operands[0].Text is not { } xObjectName ||
                resources is null ||
                !resources.TryGetValue("XObject", out var xObjectResourcesValue) ||
                document.Reader.ResolveDictionary(xObjectResourcesValue) is not { } xObjectResources ||
                !xObjectResources.TryGetValue(xObjectName, out var xObjectValue))
                return null;

            var resolvedXObject = document.Reader.ResolveReference(xObjectValue);
            if (resolvedXObject is not CosStream xObjectStream)
            {
                if (resolvedXObject is CosDictionary xObjectDictionary &&
                    ReadName(xObjectDictionary, "Subtype", document) == "Form")
                    return null;
                continue;
            }
            var xObject = xObjectStream.Dictionary;
            if (ReadName(xObject, "Subtype", document) != "Form")
                continue;

            if (ReferenceEquals(xObject, targetForm) && ++invocationCount > 1)
                return false;
            if (!activeForms.Add(xObject))
                return null;

            try
            {
                var nestedResources = resources;
                if (xObject.TryGetValue("Resources", out var nestedResourcesValue))
                {
                    nestedResources = document.Reader.ResolveDictionary(nestedResourcesValue);
                    if (nestedResources is null)
                        return null;
                }

                var result = CountInvocations(
                    new PdfContentStream(xObjectStream),
                    nestedResources,
                    targetForm,
                    document,
                    activeForms,
                    ref invocationCount,
                    ref operatorCount,
                    depth + 1);
                if (result is null || result == false)
                    return result;
            }
            finally
            {
                activeForms.Remove(xObject);
            }
        }

        return true;
    }

    private static IReadOnlyList<PdfContentOperator>? TryGetOperators(PdfContentStream content)
    {
        try
        {
            return content.GetOperators();
        }
        catch (Exception exception) when (
            exception is IOException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    private static string? ReadName(CosDictionary dictionary, string key, PdfDocument document) =>
        dictionary.TryGetValue(key, out var value) &&
        document.Reader.ResolveReference(value) is CosName name
            ? name.Text
            : null;
}